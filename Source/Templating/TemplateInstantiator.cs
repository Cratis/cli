// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
//
// Portions derived from dotnet/templating (https://github.com/dotnet/templating), licensed under the MIT license.
// Copyright (c) .NET Foundation and Contributors.

using Cratis.Templating.Configuration;
using Cratis.Templating.Expressions;
using Cratis.Templating.FileSystem;
using Cratis.Templating.Orchestration;
using Cratis.Templating.Symbols;
using Cratis.Templating.ValueForms;

namespace Cratis.Templating;

/// <summary>
/// The inputs to a template instantiation.
/// </summary>
/// <param name="Name">The name for the instantiation; null uses the manifest default or output directory name.</param>
/// <param name="OutputPath">The output directory; null uses the current directory or a named child.</param>
/// <param name="ParameterValues">User-provided parameter values keyed by symbol name.</param>
/// <param name="Baseline">The baseline name, when selected.</param>
/// <param name="DryRun">Whether to only report what would be created.</param>
/// <param name="Force">Whether to allow writing into a non-empty output directory.</param>
/// <param name="AdmitsExistingEntry">
/// Decides, given the output root and a top-level entry name, whether the entry already in a non-empty output directory is acceptable without <paramref name="Force"/>.
/// When every entry is admitted, the output is written without overwriting: files that already exist are kept and reported.
/// </param>
public record InstantiationInputs(
    string? Name,
    string? OutputPath,
    IReadOnlyDictionary<string, string> ParameterValues,
    string? Baseline = null,
    bool DryRun = false,
    bool Force = false,
    Func<string, string, bool>? AdmitsExistingEntry = null);

/// <summary>
/// The result of an instantiation.
/// </summary>
/// <param name="Name">The effective instantiation name.</param>
/// <param name="OutputRoot">The absolute output root.</param>
/// <param name="CreatedFiles">The files created, or that would be created in a dry run.</param>
/// <param name="PrimaryOutputs">The resolved primary output paths.</param>
/// <param name="SymbolValues">The resolved symbol values.</param>
/// <param name="DisabledSymbols">Symbols disabled by condition.</param>
/// <param name="KeptExisting">The paths, relative to the output root, of files that already existed and were left unchanged; empty unless existing entries were admitted.</param>
/// <param name="RestrictToCreatedFiles">Whether file-modifying post actions may only touch files this run created; set when the run was not forced.</param>
public record InstantiationResult(
    string Name,
    string OutputRoot,
    IReadOnlyList<RenderedFile> CreatedFiles,
    IReadOnlyList<string> PrimaryOutputs,
    IReadOnlyDictionary<string, string> SymbolValues,
    IReadOnlyList<string> DisabledSymbols,
    IReadOnlyList<string>? KeptExisting = null,
    bool RestrictToCreatedFiles = false)
{
    /// <summary>
    /// Gets whether a file-modifying post action may change a file: never a kept existing file and, when the run was not
    /// forced, only a file this run rendered without replacing one that was already there.
    /// </summary>
    /// <param name="path">An absolute path.</param>
    /// <returns>True when the path may be modified.</returns>
    public bool MayModify(string path)
    {
        if (IsKeptExisting(path)) return false;
        if (!RestrictToCreatedFiles) return true;
        var full = Path.GetFullPath(path);
        return CreatedFiles.Any(file => !file.ReplacedExisting && string.Equals(Path.GetFullPath(file.Path), full, StringComparison.Ordinal));
    }

    /// <summary>
    /// Gets whether a path is a file that already existed and was left unchanged, so post actions must not edit it.
    /// </summary>
    /// <param name="path">An absolute path.</param>
    /// <returns>True when the path is a kept existing file.</returns>
    public bool IsKeptExisting(string path)
    {
        if (KeptExisting is not { Count: > 0 }) return false;
        var relative = Path.GetRelativePath(OutputRoot, path).Replace('\\', '/');
        return KeptExisting.Any(kept => string.Equals(kept.Replace('\\', '/'), relative, StringComparison.Ordinal));
    }
}

/// <summary>
/// Instantiates templates: resolves the name and output directory with dotnet-new semantics
/// (<c language="csharp">preferNameDirectory</c>, <c language="csharp">preferDefaultName</c>, <c language="csharp">defaultName</c>), applies baselines, resolves
/// symbols, renders, and collects primary outputs.
/// </summary>
public class TemplateInstantiator
{
    static readonly char[] _invalidDirectoryNameCharacters = [.. Path.GetInvalidFileNameChars(), '/', '\\', ':'];
    static readonly HashSet<string> _deviceNames =
        [with(StringComparer.OrdinalIgnoreCase), "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$", "CLOCK$"];
    static readonly HashSet<string> _numberedDevicePrefixes = [with(StringComparer.OrdinalIgnoreCase), "COM", "LPT"];

    readonly ValueFormRegistry _forms;
    readonly TemplateRenderer _renderer;

    /// <summary>
    /// Initializes a new instance of the <see cref="TemplateInstantiator"/> class.
    /// </summary>
    /// <param name="forms">The value form registry.</param>
    public TemplateInstantiator(ValueFormRegistry? forms = null)
    {
        _forms = forms ?? ValueFormRegistry.Empty;
        _renderer = new TemplateRenderer(_forms);
    }

    /// <summary>
    /// Instantiates a template from an unpacked template directory.
    /// </summary>
    /// <param name="manifest">The parsed manifest.</param>
    /// <param name="templateRoot">The template root directory (the one containing .template.config).</param>
    /// <param name="inputs">The instantiation inputs.</param>
    /// <returns>The instantiation result.</returns>
    /// <exception cref="InvalidTemplateManifest">Thrown when the manifest violates the template.json contract.</exception>
    public InstantiationResult Instantiate(TemplateConfig manifest, string templateRoot, InstantiationInputs inputs)
    {
        var (name, fromManifest) = ResolveName(manifest, inputs);
        var invocationRoot = Environment.CurrentDirectory;
        var inferred = fromManifest && manifest.PreferNameDirectory && inputs.OutputPath is null;
        var outputRoot = Path.GetFullPath(inferred
            ? ResolveInferredOutputRoot(invocationRoot, name)
            : ResolveOutputRoot(manifest, inputs, invocationRoot, name));

        var keepExisting = !inputs.Force && HoldsOnlyAdmittedEntries(outputRoot, inputs.AdmitsExistingEntry);
        if (!inputs.DryRun)
        {
            var directory = CreateOutputDirectory(outputRoot, inputs.Force || keepExisting);
            if (inferred)
            {
                ValidateInferredOutputRoot(invocationRoot, outputRoot, name);
                if (FileSystemLinks.IsLink(directory))
                {
                    throw new InvalidTemplateManifest($"The inferred output directory '{outputRoot}' must not be a link or reparse point.");
                }
            }
        }

        var parameters = ApplyBaseline(manifest, inputs);
        var resolver = new SymbolResolver(_forms);
        var hostData = new Dictionary<string, string> { ["name"] = name };
        var symbols = resolver.Resolve(manifest, parameters, name, hostData);
        ValidateRequiredParameters(manifest, symbols, parameters);

        List<string>? kept = keepExisting ? [] : null;
        var rendered = _renderer.Render(manifest, templateRoot, outputRoot, symbols.Values, symbols.DisabledSymbols, inputs.DryRun, kept);
        var primaryOutputs = ResolvePrimaryOutputs(manifest, outputRoot, symbols.Values, symbols.DisabledSymbols, name);

        return new InstantiationResult(name, outputRoot, rendered, primaryOutputs, symbols.Values, symbols.DisabledSymbols, kept ?? [], !inputs.Force);
    }

    static (string Name, bool FromManifest) ResolveName(TemplateConfig manifest, InstantiationInputs inputs)
    {
        if (manifest.PreferDefaultName && manifest.DefaultName is not null && inputs.Name is not null && inputs.Name != manifest.DefaultName)
        {
            throw new InvalidTemplateManifest(
                $"template '{manifest.ShortName}' prefers its default name '{manifest.DefaultName}' — the name cannot be changed.");
        }
        if (inputs.Name is not null) return (inputs.Name, false);
        if (manifest.DefaultName is not null) return (manifest.DefaultName, true);
        return (inputs.OutputPath is not null ? Path.GetFileName(Path.GetFullPath(inputs.OutputPath)) : new DirectoryInfo(Environment.CurrentDirectory).Name, false);
    }

    static string ResolveOutputRoot(TemplateConfig manifest, InstantiationInputs inputs, string invocationRoot, string name) =>
        inputs.OutputPath ?? (manifest.PreferNameDirectory ? Path.Combine(invocationRoot, name) : invocationRoot);

    static string ResolveInferredOutputRoot(string invocationRoot, string name)
    {
        if (!IsSinglePathComponent(name))
        {
            throw new InvalidTemplateManifest("The inferred output directory name must be a single path component.");
        }

        var outputRoot = OutputRoot.Resolve(invocationRoot, name);
        ValidateInferredOutputRoot(invocationRoot, outputRoot, name);
        return outputRoot;
    }

    static void ValidateInferredOutputRoot(string invocationRoot, string outputRoot, string name)
    {
        if (!OutputRoot.IsStrictPhysicalDescendant(invocationRoot, outputRoot, name))
        {
            throw new InvalidTemplateManifest($"The inferred output directory '{outputRoot}' must resolve to a descendant with the name '{name}'.");
        }
    }

    static bool HoldsOnlyAdmittedEntries(string outputRoot, Func<string, string, bool>? admits)
    {
        if (admits is null || !Directory.Exists(outputRoot)) return false;
        var entries = Directory.EnumerateFileSystemEntries(outputRoot).Select(Path.GetFileName).ToArray();
        return entries.Length > 0 && entries.All(entry => admits(outputRoot, entry!));
    }

    static DirectoryInfo CreateOutputDirectory(string outputRoot, bool force)
    {
        if (!force && Directory.Exists(outputRoot) && Directory.EnumerateFileSystemEntries(outputRoot).Any())
        {
            throw new OutputDirectoryNotEmpty(
                $"output directory '{outputRoot}' is not empty. Use --force to allow writing into it.");
        }
        return Directory.CreateDirectory(outputRoot);
    }

    static bool IsSinglePathComponent(string name) =>
        name.Length > 0 && name.IndexOfAny(_invalidDirectoryNameCharacters) < 0
        && name[^1] is not ('.' or ' ') && !IsDeviceName(name);

    static bool IsDeviceName(string component)
    {
        var name = component.Split('.', 2)[0].TrimEnd(' ');
        return _deviceNames.Contains(name) || IsNumberedDeviceName(name);
    }

    static bool IsNumberedDeviceName(string name) =>
        name.Length == 4 && _numberedDevicePrefixes.Contains(name[..3]) && "0123456789¹²³".Contains(name[3]);

    static Dictionary<string, string> ApplyBaseline(TemplateConfig manifest, InstantiationInputs inputs)
    {
        var parameters = new Dictionary<string, string>(inputs.ParameterValues, StringComparer.Ordinal);
        if (inputs.Baseline is null)
        {
            return parameters;
        }

        if (!manifest.Baselines.TryGetValue(inputs.Baseline, out var baseline))
        {
            throw new InvalidTemplateManifest(
                $"baseline '{inputs.Baseline}' is not defined. Known baselines: {string.Join(", ", manifest.Baselines.Keys.Order())}.");
        }

        foreach (var (symbol, value) in baseline.Symbols)
        {
            // User-provided values win over baseline defaults.
            if (!parameters.ContainsKey(symbol))
            {
                parameters[symbol] = value;
            }
        }
        return parameters;
    }

    static void ValidateRequiredParameters(
        TemplateConfig manifest,
        ResolvedSymbols symbols,
        Dictionary<string, string> provided)
    {
        foreach (var (name, symbol) in manifest.Symbols)
        {
            if (symbol.Type != SymbolType.Parameter || symbols.DisabledSymbols.Contains(name))
            {
                continue;
            }

            var required = symbol.IsRequired is not null && ExpressionEvaluator.EvaluateBoolean(symbol.IsRequired, ExpressionDialect.Cpp2, symbols.Values);
            if (required && !provided.ContainsKey(name) && symbol.DefaultValue is null)
            {
                throw new SymbolResolutionError(
                    $"parameter '{name}' is required by template '{manifest.ShortName}' but no value was provided.");
            }
        }
    }

    static List<string> ResolvePrimaryOutputs(
        TemplateConfig manifest,
        string outputRoot,
        IReadOnlyDictionary<string, string> symbols,
        IReadOnlyList<string> disabled,
        string name)
    {
        var outputs = new List<string>();
        foreach (var output in manifest.PrimaryOutputs)
        {
            if (output.Condition is not null
                && !ExpressionEvaluator.EvaluateBoolean(output.Condition, ExpressionDialect.Cpp2, symbols))
            {
                continue;
            }

            var (content, paths) = TokenAssembly.Build(manifest, symbols, disabled, ValueFormRegistry.Empty, output.Path);
            _ = content;
            var resolved = paths.ReplacePath(output.Path);
            if (manifest.SourceName is not null)
            {
                foreach (var form in ValueFormRegistry.SourceNameDefaultForms)
                {
                    resolved = resolved.Replace(
                        ValueFormRegistry.Empty.Apply(form, manifest.SourceName),
                        ValueFormRegistry.Empty.Apply(form, name),
                        StringComparison.Ordinal);
                }
            }
            outputs.Add(OutputRoot.Resolve(outputRoot, resolved));
        }
        return outputs;
    }
}
