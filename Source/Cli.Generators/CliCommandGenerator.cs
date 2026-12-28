// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Cli.Generators;

/// <summary>
/// Incremental source generator that discovers <c language="csharp">[CliCommand]</c>-attributed classes
/// and generates Spectre.Console.Cli registration code and LLM context descriptors.
/// </summary>
/// <remarks>
/// Every command must declare its effect with <c language="csharp">[CommandEffect]</c>; a command without one fails the
/// build with CRATISCLI001, and a read-only command that prompts for confirmation fails it with CRATISCLI002.
/// </remarks>
[Generator]
public class CliCommandGenerator : IIncrementalGenerator
{
    const string CommandEffectAttributeName = "Cratis.Cli.Registration.CommandEffectAttribute";
    const string ConfirmationPromptMethodName = "GetConfirmationPrompt";
    const string ConfirmationHelperTypeName = "ConfirmationHelper";

    static readonly DiagnosticDescriptor _missingCommandEffect = new(
        id: "CRATISCLI001",
        title: "CLI command does not declare its effect",
        messageFormat: "Command '{0}' must declare its effect with [CommandEffect(...)] so 'cratis llm-context' can tell agents whether it changes state",
        category: "Cratis.Cli",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    static readonly DiagnosticDescriptor _readOnlyCommandRequiresConfirmation = new(
        id: "CRATISCLI002",
        title: "Read-only CLI command prompts for confirmation",
        messageFormat: "Command '{0}' is declared [CommandEffect(CommandEffect.ReadOnly)] but prompts for confirmation; a command that asks before it acts changes state, so declare the effect it has",
        category: "Cratis.Cli",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    // ── Internal data records ──────────────────────────────────────────────────

    sealed record BranchInfo(
        string FullName,
        string CliName,
        string Description,
        string? ParentFullName);

    sealed record ExampleData(
        ImmutableArray<string> Args,
        string? CommandName);

    sealed record LlmOptionData(
        string Name,
        string Type,
        string Description,
        string? CommandName);

    sealed record LlmAdviceData(
        string Format,
        string Reason,
        string? CommandName);

    sealed record CommandReg(
        string TypeFullName,
        string LeafName,
        string Description,
        string? LlmDescription,
        string? BranchFullName,
        bool IsHidden,
        bool ExcludeFromLlm,
        ImmutableArray<ExampleData> Examples,
        ImmutableArray<LlmOptionData> LlmOptions,
        ImmutableArray<LlmAdviceData> OutputAdvices,
        bool InheritsEventStoreSettings,
        string? Effect,
        bool RequiresConfirmation,
        bool IsBranchDefault,
        bool IsDefault,
        Location Location);

    // ── Initialize ─────────────────────────────────────────────────────────────

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var branches = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "Cratis.Cli.Registration.CliBranchAttribute",
                static (node, _) => node is ClassDeclarationSyntax,
                static (ctx, _) => GetBranchInfo(ctx))
            .Collect();

        var commands = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "Cratis.Cli.Registration.CliCommandAttribute",
                static (node, _) => node is ClassDeclarationSyntax,
                static (ctx, ct) => GetCommandRegs(ctx, ct))
            .SelectMany(static (arr, _) => arr)
            .Collect();

        context.RegisterSourceOutput(
            branches.Combine(commands),
            static (spc, pair) => Emit(spc, pair.Left, pair.Right));
    }

    // ── Extraction helpers ─────────────────────────────────────────────────────

    static BranchInfo GetBranchInfo(GeneratorAttributeSyntaxContext ctx)
    {
        var symbol = (INamedTypeSymbol)ctx.TargetSymbol;
        var attr = ctx.Attributes[0];

        var cliName = (string)attr.ConstructorArguments[0].Value!;
        var description = (string)attr.ConstructorArguments[1].Value!;

        string? parentFullName = null;
        if (symbol.ContainingType != null)
        {
            var parentHasBranch = symbol.ContainingType.GetAttributes()
                .Any(a => a.AttributeClass?.ToDisplayString() == "Cratis.Cli.Registration.CliBranchAttribute");
            if (parentHasBranch)
                parentFullName = symbol.ContainingType.ToDisplayString();
        }

        return new BranchInfo(symbol.ToDisplayString(), cliName, description, parentFullName);
    }

    static ImmutableArray<CommandReg> GetCommandRegs(GeneratorAttributeSyntaxContext ctx, CancellationToken ct)
    {
        var symbol = (INamedTypeSymbol)ctx.TargetSymbol;
        var allAttrs = symbol.GetAttributes();

        // All [CliCommand] applications on this class (AllowMultiple = true)
        var cliCmdAttrs = ctx.Attributes;

        var examples = allAttrs
            .Where(a => a.AttributeClass?.ToDisplayString() == "Cratis.Cli.Registration.CliExampleAttribute")
            .Select(a =>
            {
                var args = a.ConstructorArguments[0].Values
                    .Select(v => (string)v.Value!)
                    .ToImmutableArray();
                var commandName = a.NamedArguments.FirstOrDefault(n => n.Key == "CommandName").Value.Value as string;
                return new ExampleData(args, commandName);
            })
            .ToImmutableArray();

        var llmOpts = allAttrs
            .Where(a => a.AttributeClass?.ToDisplayString() == "Cratis.Cli.Registration.LlmOptionAttribute")
            .Select(a => new LlmOptionData(
                (string)a.ConstructorArguments[0].Value!,
                (string)a.ConstructorArguments[1].Value!,
                (string)a.ConstructorArguments[2].Value!,
                a.NamedArguments.FirstOrDefault(n => n.Key == "CommandName").Value.Value as string))
            .ToImmutableArray();

        var advices = allAttrs
            .Where(a => a.AttributeClass?.ToDisplayString() == "Cratis.Cli.Registration.LlmOutputAdviceAttribute")
            .Select(a => new LlmAdviceData(
                (string)a.ConstructorArguments[0].Value!,
                (string)a.ConstructorArguments[1].Value!,
                a.NamedArguments.FirstOrDefault(n => n.Key == "CommandName").Value.Value as string))
            .ToImmutableArray();

        var llmDescription = allAttrs
            .FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "Cratis.Cli.Registration.LlmDescriptionAttribute")
            ?.ConstructorArguments[0].Value as string;

        var inheritsEventStore = InheritsEventStoreSettings(symbol);
        var effect = GetEffect(allAttrs);
        var requiresConfirmation = RequiresConfirmation(symbol, ct);
        var location = ((ClassDeclarationSyntax)ctx.TargetNode).Identifier.GetLocation();

        var result = ImmutableArray.CreateBuilder<CommandReg>(cliCmdAttrs.Length);
        foreach (var attr in cliCmdAttrs)
        {
            var leafName = (string)attr.ConstructorArguments[0].Value!;
            var description = (string)attr.ConstructorArguments[1].Value!;
            var isHidden = attr.NamedArguments.FirstOrDefault(n => n.Key == "IsHidden").Value.Value is true;
            var excludeFromLlm = attr.NamedArguments.FirstOrDefault(n => n.Key == "ExcludeFromLlm").Value.Value is true;
            var isBranchDefault = attr.NamedArguments.FirstOrDefault(n => n.Key == "IsBranchDefault").Value.Value is true;
            var isDefault = attr.NamedArguments.FirstOrDefault(n => n.Key == "IsDefault").Value.Value is true;

            string? branchFullName = null;
            var branchArg = attr.NamedArguments.FirstOrDefault(n => n.Key == "Branch");
            if (branchArg.Value.Kind == TypedConstantKind.Type)
                branchFullName = (branchArg.Value.Value as INamedTypeSymbol)?.ToDisplayString();

            result.Add(new CommandReg(
                symbol.ToDisplayString(),
                leafName,
                description,
                llmDescription,
                branchFullName,
                isHidden,
                excludeFromLlm,
                examples,
                llmOpts,
                advices,
                inheritsEventStore,
                effect,
                requiresConfirmation,
                isBranchDefault,
                isDefault,
                location));
        }

        return result.MoveToImmutable();
    }

    /// <summary>
    /// Gets the name of the <c language="csharp">CommandEffect</c> member declared by <c language="csharp">[CommandEffect]</c>,
    /// or <see langword="null"/> when the attribute is missing or its value cannot be resolved.
    /// </summary>
    static string? GetEffect(ImmutableArray<AttributeData> attributes)
    {
        var attribute = attributes.FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == CommandEffectAttributeName);
        if (attribute is null || attribute.ConstructorArguments.Length == 0)
            return null;

        var argument = attribute.ConstructorArguments[0];
        if (argument.Type is not INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType)
            return null;

        return enumType.GetMembers()
            .OfType<IFieldSymbol>()
            .FirstOrDefault(f => f.HasConstantValue && Equals(f.ConstantValue, argument.Value))
            ?.Name;
    }

    /// <summary>
    /// Determines whether a command prompts for confirmation through the existing mechanisms: overriding
    /// <c language="csharp">ChronicleCommand.GetConfirmationPrompt</c> anywhere in its own class hierarchy, or calling
    /// <c language="csharp">ConfirmationHelper</c> from its own declaration.
    /// </summary>
    static bool RequiresConfirmation(INamedTypeSymbol symbol, CancellationToken cancellationToken)
    {
        for (var current = symbol; current != null; current = current.BaseType)
        {
            var overridesPrompt = current.GetMembers(ConfirmationPromptMethodName)
                .OfType<IMethodSymbol>()
                .Any(m => m.IsOverride);
            if (overridesPrompt)
                return true;
        }

        return symbol.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(cancellationToken))
            .SelectMany(syntax => syntax.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            .Any(access => access.Expression switch
            {
                IdentifierNameSyntax name => name.Identifier.ValueText == ConfirmationHelperTypeName,
                MemberAccessExpressionSyntax qualified => qualified.Name.Identifier.ValueText == ConfirmationHelperTypeName,
                _ => false,
            });
    }

    static bool InheritsEventStoreSettings(INamedTypeSymbol symbol)
    {
        var baseType = symbol.BaseType;
        while (baseType != null)
        {
            if (baseType.IsGenericType && baseType.TypeArguments.Length > 0)
            {
                if (baseType.TypeArguments[0] is INamedTypeSymbol settingsType)
                    return TypeInheritsFrom(settingsType, "EventStoreSettings");
            }

            baseType = baseType.BaseType;
        }

        return false;
    }

    static bool TypeInheritsFrom(INamedTypeSymbol type, string name)
    {
        var current = type.BaseType;
        while (current != null)
        {
            if (current.Name == name)
                return true;
            current = current.BaseType;
        }

        return false;
    }

    // ── Emit ───────────────────────────────────────────────────────────────────

    static void Emit(
        SourceProductionContext spc,
        ImmutableArray<BranchInfo> branches,
        ImmutableArray<CommandReg> commands)
    {
        var branchByFullName = new Dictionary<string, BranchInfo>();
        foreach (var b in branches)
            branchByFullName[b.FullName] = b;

        ReportEffectDiagnostics(spc, commands);
        EmitCliApp(spc, branchByFullName, commands);
        EmitLlmContext(spc, branchByFullName, commands);
    }

    /// <summary>
    /// Fails the build for a command that does not declare its effect, or that declares itself read-only while
    /// prompting for confirmation. A class registered under several names is reported once.
    /// </summary>
    static void ReportEffectDiagnostics(SourceProductionContext spc, ImmutableArray<CommandReg> commands)
    {
        foreach (var cmd in commands.GroupBy(c => c.TypeFullName).Select(g => g.First()))
        {
            if (cmd.Effect is null)
                spc.ReportDiagnostic(Diagnostic.Create(_missingCommandEffect, cmd.Location, cmd.TypeFullName));
            else if (cmd.Effect == "ReadOnly" && cmd.RequiresConfirmation)
                spc.ReportDiagnostic(Diagnostic.Create(_readOnlyCommandRequiresConfirmation, cmd.Location, cmd.TypeFullName));
        }
    }

    // ── Spectre registration ───────────────────────────────────────────────────

    static void EmitCliApp(
        SourceProductionContext spc,
        Dictionary<string, BranchInfo> branchByFullName,
        ImmutableArray<CommandReg> commands)
    {
        // Build branch → child-commands map
        var cmdsByBranch = new Dictionary<string, List<CommandReg>>();
        foreach (var cmd in commands)
        {
            var key = cmd.BranchFullName ?? "(root)";
            if (!cmdsByBranch.TryGetValue(key, out var list))
                cmdsByBranch[key] = list = [];
            list.Add(cmd);
        }

        // Build parent-branch → child-branches map
        var subBranches = new Dictionary<string, List<BranchInfo>>();
        foreach (var b in branchByFullName.Values)
        {
            var parentKey = b.ParentFullName ?? "(root)";
            if (!subBranches.TryGetValue(parentKey, out var list))
                subBranches[parentKey] = list = [];
            list.Add(b);
        }

        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("// Copyright (c) Cratis. All rights reserved.");
        sb.AppendLine("// Licensed under the MIT license. See LICENSE file in the project root for full license information.");
        sb.AppendLine();
        sb.AppendLine("using Spectre.Console.Cli;");
        sb.AppendLine();
        sb.AppendLine("namespace Cratis.Cli;");
        sb.AppendLine();
        sb.AppendLine("public static partial class CliApp");
        sb.AppendLine("{");
        sb.AppendLine("    static void RegisterDiscoveredCommands(IConfigurator config)");
        sb.AppendLine("    {");

        var topBranches = GetOrEmpty(subBranches, "(root)");
        foreach (var branch in topBranches.OrderBy(b => b.CliName))
            EmitBranchNode(sb, branch, "config", branchByFullName, cmdsByBranch, subBranches, 2);

        foreach (var cmd in GetOrEmpty(cmdsByBranch, "(root)").OrderBy(c => c.LeafName))
            EmitCommandLine(sb, cmd, "config", BuildCommandPath(cmd, branchByFullName), 2);

        sb.AppendLine("    }");
        sb.AppendLine("}");

        spc.AddSource("CliApp.RegisterDiscoveredCommands.g.cs", sb.ToString());
    }

    static void EmitBranchNode(
        StringBuilder sb,
        BranchInfo branch,
        string parentVar,
        Dictionary<string, BranchInfo> branchByFullName,
        Dictionary<string, List<CommandReg>> cmdsByBranch,
        Dictionary<string, List<BranchInfo>> subBranches,
        int depth)
    {
        var pad = Pad(depth);
        var varName = "_" + branch.CliName.Replace("-", "");
        sb.AppendLine($"{pad}{parentVar}.AddBranch(\"{branch.CliName}\", {varName} =>");
        sb.AppendLine($"{pad}{{");
        sb.AppendLine($"{pad}    {varName}.SetDescription(\"{Escape(branch.Description)}\");");

        var children = GetOrEmpty(subBranches, branch.FullName);
        foreach (var child in children.OrderBy(b => b.CliName))
            EmitBranchNode(sb, child, varName, branchByFullName, cmdsByBranch, subBranches, depth + 1);

        var cmds = GetOrEmpty(cmdsByBranch, branch.FullName);
        foreach (var cmd in cmds.Where(c => c.IsBranchDefault))
            sb.AppendLine($"{pad}    {varName}.SetDefaultCommand<{cmd.TypeFullName}>();");
        foreach (var cmd in cmds.Where(c => !c.IsBranchDefault).OrderBy(c => c.LeafName))
        {
            EmitCommandLine(sb, cmd, varName, BuildCommandPath(cmd, branchByFullName), depth + 1);
            if (cmd.IsDefault)
                sb.AppendLine($"{pad}    {varName}.SetDefaultCommand<{cmd.TypeFullName}>();");
        }

        sb.AppendLine($"{pad}}});");
    }

    static void EmitCommandLine(StringBuilder sb, CommandReg cmd, string parentVar, string path, int depth)
    {
        var pad = Pad(depth);
        var typeName = cmd.TypeFullName;

        var relevantExamples = cmd.Examples
            .Where(e => e.CommandName == null || e.CommandName == cmd.LeafName)
            .ToList();

        sb.Append($"{pad}{parentVar}.AddCommand<{typeName}>(\"{cmd.LeafName}\")");

        // Always chain description on next line for readability
        sb.AppendLine();
        sb.AppendLine($"{pad}    .WithDescription(\"{Escape(cmd.Description)}\")");
        sb.Append($"{pad}    .WithData(\"{Escape(path)}\")");

        foreach (var ex in relevantExamples)
        {
            var argsJoined = string.Join(", ", ex.Args.Select(a => $"\"{Escape(a)}\""));
            sb.AppendLine();
            sb.Append($"{pad}    .WithExample({argsJoined})");
        }

        if (cmd.IsHidden)
        {
            sb.AppendLine();
            sb.Append($"{pad}    .IsHidden()");
        }

        sb.AppendLine(";");
    }

    // ── LLM context ────────────────────────────────────────────────────────────

    static void EmitLlmContext(
        SourceProductionContext spc,
        Dictionary<string, BranchInfo> branchByFullName,
        ImmutableArray<CommandReg> commands)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("// Copyright (c) Cratis. All rights reserved.");
        sb.AppendLine("// Licensed under the MIT license. See LICENSE file in the project root for full license information.");
        sb.AppendLine();
        sb.AppendLine("namespace Cratis.Cli.Commands.LlmContext;");
        sb.AppendLine();
        sb.AppendLine("public partial class LlmContextCommand");
        sb.AppendLine("{");

        EmitBuildCommandGroups(sb, branchByFullName, commands);
        sb.AppendLine();
        EmitBuildOutputAdvice(sb, branchByFullName, commands);

        sb.AppendLine("}");
        spc.AddSource("LlmContextCommand.Generated.g.cs", sb.ToString());
    }

    static void EmitBuildCommandGroups(
        StringBuilder sb,
        Dictionary<string, BranchInfo> branchByFullName,
        ImmutableArray<CommandReg> commands)
    {
        sb.AppendLine("    static System.Collections.Generic.IReadOnlyList<CommandGroupDescriptor> BuildDiscoveredCommandGroups() =>");
        sb.AppendLine("    [");

        // Build parent → child branch map
        var subBranchMap = new Dictionary<string, List<string>>();
        foreach (var b in branchByFullName.Values)
        {
            var parentKey = b.ParentFullName ?? "(root)";
            if (!subBranchMap.TryGetValue(parentKey, out var list))
                subBranchMap[parentKey] = list = [];
            list.Add(b.FullName);
        }

        // Build branch → direct commands map (only visible commands)
        var cmdsByBranch = new Dictionary<string, List<CommandReg>>();
        foreach (var cmd in commands.Where(c => !c.ExcludeFromLlm).Select(c => AsBranchPath(c, branchByFullName)))
        {
            var key = cmd.BranchFullName ?? "(root)";
            if (!cmdsByBranch.TryGetValue(key, out var list))
                cmdsByBranch[key] = list = [];
            list.Add(cmd);
        }

        // Emit top-level branches (depth 1), then root commands
        var topBranches = subBranchMap.TryGetValue("(root)", out var tb) ? tb : [];
        foreach (var branchKey in topBranches.OrderBy(k => branchByFullName[k].CliName))
            EmitCommandGroupNode(sb, branchKey, branchByFullName, subBranchMap, cmdsByBranch, 2);

        // Root-level commands
        if (cmdsByBranch.TryGetValue("(root)", out var rootCmds))
        {
            sb.AppendLine("        new(");
            sb.AppendLine("            \"(root)\",");
            sb.AppendLine("            \"Root-level commands\",");
            sb.AppendLine("            null,");
            sb.AppendLine("            [");
            foreach (var cmd in rootCmds.OrderBy(c => c.LeafName))
                EmitCommandDescriptor(sb, cmd, suppressInherited: false, indent: 16);
            sb.AppendLine("            ],");
            sb.AppendLine("            null),");
        }

        sb.AppendLine("    ];");
    }

    /// <summary>
    /// Recursively emits a <c language="csharp">CommandGroupDescriptor</c> for the given branch, including
    /// its sub-branches as <c language="csharp">SubGroups</c>. Hoists inherited event-store options to the
    /// highest possible group level — either when ALL direct commands inherit them, or when
    /// any child group would hoist (consolidating repetition at the parent). Once hoisted at
    /// a level, all descendants have their inherited options suppressed.
    /// </summary>
    static void EmitCommandGroupNode(
        StringBuilder sb,
        string branchFullName,
        Dictionary<string, BranchInfo> branchByFullName,
        Dictionary<string, List<string>> subBranchMap,
        Dictionary<string, List<CommandReg>> cmdsByBranch,
        int depth,
        bool parentHoisted = false)
    {
        var branch = branchByFullName[branchFullName];
        var pad = Pad(depth);

        var directCmds = cmdsByBranch.TryGetValue(branchFullName, out var dc) ? dc : [];
        var childBranches = subBranchMap.TryGetValue(branchFullName, out var cb) ? cb : [];

        // Count child branches whose direct commands ALL inherit event-store settings
        var childrenThatWouldHoist = childBranches
            .Where(childKey =>
            {
                var childCmds = cmdsByBranch.TryGetValue(childKey, out var cc) ? cc : [];
                return childCmds.Count > 0 && childCmds.All(c => c.InheritsEventStoreSettings);
            })
            .ToList();

        // Hoist at this group level when parent hasn't already hoisted AND either:
        //   (a) all direct commands inherit (original rule), or
        //   (b) any child group would hoist — bubble up to avoid repeating at every sub-group
        var hoistInherited = !parentHoisted && (
            (directCmds.Count > 0 && directCmds.All(c => c.InheritsEventStoreSettings)) ||
            childrenThatWouldHoist.Count > 0);

        // Once hoisted here (or already hoisted by an ancestor), suppress in all descendants
        var suppressInDescendants = parentHoisted || hoistInherited;

        sb.AppendLine($"{pad}new(");
        sb.AppendLine($"{pad}    \"{Escape(branch.CliName)}\",");
        sb.AppendLine($"{pad}    \"{Escape(branch.Description)}\",");

        // InheritedOptions at group level
        if (hoistInherited)
            sb.AppendLine($"{pad}    EventStoreOptions(),");
        else
            sb.AppendLine($"{pad}    null,");

        // Commands (null if none)
        if (directCmds.Count > 0)
        {
            sb.AppendLine($"{pad}    [");
            foreach (var cmd in directCmds.OrderBy(c => c.LeafName))
                EmitCommandDescriptor(sb, cmd, suppressInherited: suppressInDescendants, indent: (depth + 2) * 4);
            sb.AppendLine($"{pad}    ],");
        }
        else
        {
            sb.AppendLine($"{pad}    null,");
        }

        // SubGroups (null if none)
        if (childBranches.Count > 0)
        {
            sb.AppendLine($"{pad}    [");
            foreach (var childKey in childBranches.OrderBy(k => branchByFullName[k].CliName))
                EmitCommandGroupNode(sb, childKey, branchByFullName, subBranchMap, cmdsByBranch, depth + 2, parentHoisted: suppressInDescendants);
            sb.AppendLine($"{pad}    ]),");
        }
        else
        {
            sb.AppendLine($"{pad}    null),");
        }
    }

    static void EmitCommandDescriptor(StringBuilder sb, CommandReg cmd, bool suppressInherited, int indent)
    {
        var allOpts = cmd.LlmOptions
            .Where(o => o.CommandName == null || o.CommandName == cmd.LeafName)
            .ToList();

        // Positional arguments have names wrapped in <>, named options start with - or --
        var args = allOpts.Where(o => o.Name.StartsWith("<")).ToList();
        var opts = allOpts.Where(o => !o.Name.StartsWith("<")).ToList();

        var pad = new string(' ', indent);
        var description = cmd.LlmDescription ?? cmd.Description;

        sb.AppendLine($"{pad}new CommandDescriptor(");
        sb.AppendLine($"{pad}    \"{Escape(cmd.LeafName)}\",");
        sb.AppendLine($"{pad}    \"{Escape(description)}\",");

        // Effect — a missing declaration is reported as CRATISCLI001; the most cautious value keeps the generated
        // code compiling so that diagnostic is the only error the build shows.
        sb.AppendLine($"{pad}    global::Cratis.Cli.Registration.CommandEffect.{cmd.Effect ?? "Destructive"},");
        sb.AppendLine($"{pad}    {(cmd.RequiresConfirmation ? "true" : "false")},");

        // InheritedOptions — suppress when this group or an ancestor already hoists them
        if (!suppressInherited && cmd.InheritsEventStoreSettings)
            sb.AppendLine($"{pad}    EventStoreOptions(),");
        else
            sb.AppendLine($"{pad}    null,");

        // Positional arguments
        if (args.Count > 0)
        {
            sb.AppendLine($"{pad}    [");
            foreach (var arg in args)
                sb.AppendLine($"{pad}        new OptionDescriptor(\"{Escape(arg.Name)}\", \"{Escape(arg.Type)}\", \"{Escape(arg.Description)}\"),");
            sb.AppendLine($"{pad}    ],");
        }
        else
        {
            sb.AppendLine($"{pad}    null,");
        }

        // Named options/flags
        if (opts.Count > 0)
        {
            sb.AppendLine($"{pad}    [");
            foreach (var opt in opts)
                sb.AppendLine($"{pad}        new OptionDescriptor(\"{Escape(opt.Name)}\", \"{Escape(opt.Type)}\", \"{Escape(opt.Description)}\"),");
            sb.AppendLine($"{pad}    ]),");
        }
        else
        {
            sb.AppendLine($"{pad}    null),");
        }
    }

    static void EmitBuildOutputAdvice(
        StringBuilder sb,
        Dictionary<string, BranchInfo> branchByFullName,
        ImmutableArray<CommandReg> commands)
    {
        sb.AppendLine("    static System.Collections.Generic.IReadOnlyList<CommandOutputAdvice> BuildDiscoveredOutputAdvice() =>");
        sb.AppendLine("    [");

        foreach (var cmd in commands)
        {
            foreach (var advice in cmd.OutputAdvices.Where(a => a.CommandName == null || a.CommandName == cmd.LeafName))
            {
                var path = BuildCommandPath(cmd, branchByFullName);
                sb.AppendLine($"        new CommandOutputAdvice(\"{Escape(path)}\", \"{Escape(advice.Format)}\", \"{Escape(advice.Reason)}\"),");
            }
        }

        sb.AppendLine("    ];");
    }

    /// <summary>
    /// Describes a branch's default command by the branch's own path: <c>cratis direct mcp</c> runs the default command
    /// of the <c>mcp</c> branch, so it is listed as the command <c>mcp</c> in the parent group rather than as a child.
    /// </summary>
    static CommandReg AsBranchPath(CommandReg cmd, Dictionary<string, BranchInfo> branchByFullName) =>
        cmd.IsBranchDefault && cmd.BranchFullName != null && branchByFullName.TryGetValue(cmd.BranchFullName, out var branch)
            ? cmd with { LeafName = branch.CliName, BranchFullName = branch.ParentFullName }
            : cmd;

    static string BuildCommandPath(CommandReg cmd, Dictionary<string, BranchInfo> branchByFullName)
    {
        cmd = AsBranchPath(cmd, branchByFullName);
        var segments = new List<string> { cmd.LeafName };
        var current = cmd.BranchFullName;
        while (current != null && branchByFullName.TryGetValue(current, out var branch))
        {
            segments.Insert(0, branch.CliName);
            current = branch.ParentFullName;
        }

        return string.Join(" ", segments);
    }

    static string Pad(int depth) => new(' ', depth * 4);

    /// <summary>
    /// Escapes a value for emission inside a C# string literal. Newlines and tabs have to be escaped as
    /// well as backslashes and quotes: a description written across several lines is otherwise emitted as a
    /// real line break inside the literal, and the generated file fails to compile with "Newline in
    /// constant" pointing at generated code rather than at the attribute that caused it.
    /// </summary>
    static string Escape(string s) => s
        .Replace("\\", "\\\\")
        .Replace("\"", "\\\"")
        .Replace("\r", "\\r")
        .Replace("\n", "\\n")
        .Replace("\t", "\\t");

    static List<T> GetOrEmpty<T>(Dictionary<string, List<T>> dict, string key) =>
        dict.TryGetValue(key, out var list) ? list : [];
}
