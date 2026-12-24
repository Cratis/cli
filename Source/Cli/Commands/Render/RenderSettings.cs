// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Cli.Commands.Screenplay;

namespace Cratis.Cli.Commands.Render;

/// <summary>
/// Settings for the render command.
/// </summary>
public class RenderSettings : ScreenplayDiagnosticSettings
{
    /// <summary>
    /// Gets or sets the document or folder to render.
    /// </summary>
    [CommandArgument(0, "[PATH]")]
    [Description("Screenplay (.play) file, or folder representing one logical application. Defaults to the current directory without --workspace; mutually exclusive with --workspace.")]
    public string? Path { get; set; }

    /// <summary>
    /// Gets or sets the canonical workspace envelope file, instead of a document or folder.
    /// </summary>
    [CommandOption("--workspace <FILE>")]
    [Description("Canonical Screenplay workspace file (maximum 32 MiB). Mutually exclusive with PATH; preserves its application name and identities.")]
    public string? Workspace { get; set; }

    /// <summary>
    /// Gets or sets the release-baseline file for workspace input.
    /// </summary>
    [CommandOption("--baseline <FILE>")]
    [Description("Release baseline for --workspace only. Defaults to .screenplay/release-baseline.json beside the workspace file. Baseline warnings do not change the exit code.")]
    public string? Baseline { get; set; }

    /// <summary>
    /// Gets or sets the statically bundled renderer target.
    /// </summary>
    [CommandOption("--target <TARGET>")]
    [Description("Renderer target: 'cratis' (default) or experimental 'axon'. Axon renders a Java application with the bundled Cratis.Stage.Rendering.Axon facade.")]
    public string? Target { get; set; }

    /// <summary>
    /// Gets or sets the repeatable module, feature, or slice addresses to render.
    /// </summary>
    [CommandOption("--scope <ADDRESS>")]
    [Description("Render only this authored module, feature, or slice address. Repeat to render several scopes. Release-baseline warnings still cover the whole application.")]
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Spectre.Console.Cli uses arrays for repeatable options.")]
    public string[] Scope { get; set; } = [];

    /// <summary>
    /// Gets or sets the repeatable read models to migrate from a classic reducer to a self-reducing read model.
    /// </summary>
    [CommandOption("--migrate-reducer <READMODEL>")]
    [Description("Migrate this read model (Module.Feature.Slice.ReadModel or its semantic id) from its classic IReducerFor<T> reducer to a self-reducing read model that keeps the observer identity. Deletes the old reducer file with the render. Repeat for several read models; needs a whole-application render and cannot be combined with --scope.")]
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Spectre.Console.Cli uses arrays for repeatable options.")]
    public string[] MigrateReducer { get; set; } = [];

    /// <summary>
    /// Gets or sets the repeatable origin contracts projects with their manifests.
    /// </summary>
    [CommandOption("--origin-contracts <PROJECT=MANIFEST>")]
    [Description("Use the event types of another application's rendered event contracts project instead of generating local copies: its .csproj, an equals sign, and its .json manifest. Repeat for several origins and pass the same values on every later render. Cratis target only.")]
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Spectre.Console.Cli uses arrays for repeatable options.")]
    public string[] OriginContracts { get; set; } = [];

    /// <summary>
    /// Gets or sets the directory to publish into.
    /// </summary>
    [CommandOption("--destination <DIRECTORY>")]
    [Description("Directory to publish managed artifacts into. Defaults to './out'.")]
    public string? Destination { get; set; }

    /// <summary>
    /// Gets or sets whether the scaffold owns a fresh repository root.
    /// </summary>
    [CommandOption("--repository-root")]
    [Description("Include repository-root CI files in the Cratis scaffold. Opt in only for a fresh repository root the scaffold owns; existing publication protections still apply.")]
    public bool RepositoryRoot { get; set; }

    /// <summary>
    /// Gets or sets whether an existing rendered Cratis application moves to the newest scaffold profile.
    /// </summary>
    [CommandOption("--upgrade-profile")]
    [Description("Move an existing rendered Cratis application to the newest scaffold profile (.NET 11). Without it a re-render keeps the profile the application was rendered with; new applications always use the newest. Managed scaffold files you edited are refused unless --force.")]
    public bool UpgradeProfile { get; set; }

    /// <summary>
    /// Gets or sets the destination-independent application identity.
    /// </summary>
    [CommandOption("--name <NAME>")]
    [Description("Required application identity for plain source; optional with --workspace, where it must equal the workspace name. Defaults the project name and root namespace.")]
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the generated project and solution name without changing application identity.
    /// </summary>
    [CommandOption("--project-name <NAME>")]
    [Description("Generated project and solution name. Defaults to the application name.")]
    public string? ProjectName { get; set; }

    /// <summary>
    /// Gets or sets the root namespace requested from the rendering profile.
    /// </summary>
    [CommandOption("--root-namespace <NAMESPACE>")]
    [Description("Root namespace for generated C#. Defaults to the application name independently of --project-name; does not change application identity.")]
    public string? RootNamespace { get; set; }

    /// <summary>
    /// Gets or sets the approved package set document for custom runtime packages.
    /// </summary>
    [CommandOption("--package-set <FILE>")]
    [Description("Approved package set (JSON) naming the custom runtime packages the application's ui profile may use, beyond core, scene.web and Cratis.Components. The rendered frontend installs and loads exactly these packages.")]
    public string? PackageSet { get; set; }

    /// <summary>
    /// Gets or sets the repeatable lines every generated code file starts with.
    /// </summary>
    [CommandOption("--file-header <LINE>")]
    [Description("Line every generated C#, TypeScript and JavaScript file starts with, as plain text without comment markers; the renderer writes it as a // comment. Repeat for several lines, or separate lines with \\n. {year} becomes the current UTC year. Defaults to no header. Mutually exclusive with --file-header-file.")]
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "Spectre.Console.Cli uses arrays for repeatable options.")]
    public string[] FileHeader { get; set; } = [];

    /// <summary>
    /// Gets or sets the text file holding the lines every generated code file starts with.
    /// </summary>
    [CommandOption("--file-header-file <FILE>")]
    [Description("Text file whose lines every generated C#, TypeScript and JavaScript file starts with, as plain text without comment markers. {year} becomes the current UTC year. Mutually exclusive with --file-header.")]
    public string? FileHeaderFile { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether publication is checked without writing or recovering.
    /// </summary>
    [CommandOption("--check")]
    [Description("Check without writing: exit 0 when current, 6 when changes are pending, or 5 for planning, publication, or recovery refusals.")]
    public bool Check { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether strict render acceptance is required after safe publication.
    /// </summary>
    [CommandOption("--strict")]
    [Description("Require strict acceptance after safe publication, and refuse the render when Screenplay binding excludes any slice or specification (original PLAY codes, exit 5). Exit precedence: errors 1/5/10 > strict_unaccepted 9 > changes_pending 6 > success 0; report all applicable conditions. --check never writes.")]
    public bool Strict { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the concise text view is requested.
    /// </summary>
    [CommandOption("--summary")]
    [Description("Opt in to a concise text view: destination, counts, and only writes, deletions, refusals and a pending manifest rewrite. Unchanged files are skipped. -q and explicit -o json/json-compact take precedence.")]
    public bool Summary { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the concise view lists hashes and semantic sources.
    /// </summary>
    [CommandOption("--verbose")]
    [Description("With --summary, add before/after hashes and semantic sources to each listed row. Has no effect without --summary.")]
    public bool Verbose { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether modified active managed artifacts may be replaced.
    /// </summary>
    [CommandOption("--force")]
    [Description("Replace modified active managed artifacts; never overwrite unmanaged files or remove modified stale files.")]
    public bool Force { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether edited scaffold files are kept while the model changes are rendered.
    /// </summary>
    [CommandOption("--keep-scaffold-edits")]
    [Description("Keep scaffold files you edited (Program.cs, project files, frontend shell) and render the model changes; prints a note for each kept file. Not allowed together with force or profile upgrade. Without it, edited scaffold files are refused.")]
    public bool KeepScaffoldEdits { get; set; }
}
