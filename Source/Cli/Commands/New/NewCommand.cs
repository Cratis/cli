// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Templates;
using Cratis.Templating;
using Cratis.Templating.Packages;
using Cratis.Templating.PostActions;

namespace Cratis.Cli.Commands.New;

/// <summary>
/// Instantiates templates. <c language="csharp">cratis new</c> lists the available templates; <c language="csharp">cratis new &lt;template&gt;</c>
/// instantiates one with dotnet-new compatible <c language="csharp">-n</c>/<c language="csharp">-o</c> semantics, dynamic parameters,
/// dry runs and the explicit script policy. Rendering requires no .NET installation.
/// </summary>
[LlmDescription("Create new projects from templates. Interactive wizard when run without arguments (template, language, database — single-choice questions skipped); 'cratis new list' lists the concept templates with their languages and databases; explicit invocation takes the template, --language and dynamic parameters. No .NET SDK required.")]
[CommandEffect(CommandEffect.Local)]
[CliCommand("new", "Create new projects from templates (dotnet-new compatible; interactive wizard when run without arguments, 'cratis new list' lists them)")]
[CliExample("new list")]
[CliExample("new --language csharp")]
[CliExample("new cratis --language csharp -n MyApp -o MyApp")]
[CliExample("new cratis --language csharp -n MyApp --Framework net10.0 --dry-run")]
[CliExample("new cratis-aspire --language csharp -n MyApp --allow-scripts yes")]
[CliExample("new cratis --language csharp -n MyApp --database postgresql")]
[LlmOutputAdvice("json", "JSON contains template, name, output, files, primaryOutputs and postActions with per-action outcomes — useful for scripted scaffolding.")]
public class NewCommand : AsyncCommand<NewSettings>
{
    /// <summary>
    /// Exit code: the command could not run — unknown template, acquisition failure, invalid manifest or arguments.
    /// </summary>
    public const int CouldNotRun = 2;

    /// <summary>
    /// Exit code: creation or a required post action failed.
    /// </summary>
    public const int CreationFailed = 1;

    /// <inheritdoc/>
    public override Task<int> ExecuteAsync(CommandContext context, NewSettings settings, CancellationToken cancellationToken)
    {
        var validation = settings.ValidateOptions();
        if (validation.Successful) return Run(context, settings, cancellationToken);
        ReportError(settings, "invalid options", validation.Message ?? string.Empty);
        return Task.FromResult(ExitCodes.ValidationError);
    }

    static async Task<IReadOnlyList<DiscoveredTemplate>?> ResolveTemplates(TemplatingEngine engine, NewSettings settings, string languagePackageId)
    {
        if (settings.TemplatePath is not null)
        {
            return engine.DiscoverLocal(settings.TemplatePath);
        }

        var packageId = settings.Package ?? languagePackageId;
        var selection = await NewTemplateSelection.Select(settings);
        var problem = NewTemplateSelection.PackageProblem(settings, selection, languagePackageId)
            ?? NewTemplateSelection.PackageProblem(settings, selection, settings.Package);
        if (problem is not null)
        {
            ReportError(settings, "template language unavailable", problem);
            return null;
        }
        return await engine.Acquire(packageId, NewTemplateSelection.VersionFor(selection, packageId), Environment.CurrentDirectory);
    }
    static ScriptPolicy ParseScriptPolicy(NewSettings settings, bool interactive) => settings.AllowScripts switch
    {
        "yes" => ScriptPolicy.Allow,
        "no" => ScriptPolicy.Deny,
        "prompt" when !interactive => throw new TemplatePackageAcquisitionError(
            "--allow-scripts prompt requires an interactive terminal. Pass --allow-scripts yes or --allow-scripts no explicitly."),
        "prompt" => ScriptPolicy.Prompt,
        _ => ScriptPolicy.Deny
    };

    static void RenderParameters(NewSettings settings, DiscoveredTemplate template)
    {
        if (settings.Format == "json")
        {
            OutputFormatter.WriteObject(OutputFormats.Json, new
            {
                template = template.Manifest.ShortName,
                name = template.Manifest.Name,
                parameters = TemplateParameterHelp.DescribeAll(template.Manifest)
            });
            return;
        }
        TemplateParameterHelp.Render(template.Manifest, template.Manifest.Name, OutputFormatter.Accent.ToMarkup(), OutputFormatter.Muted.ToMarkup());
    }

    static void ReportError(NewSettings settings, string headline, string detail)
    {
        if (settings.Format == "json")
        {
            OutputFormatter.WriteObject(OutputFormats.Json, new { error = headline, detail });
            return;
        }

        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine($"  [{OutputFormatter.Danger.ToMarkup()}]✗ {headline.EscapeMarkup()}[/]");
        AnsiConsole.MarkupLine($"  {detail.EscapeMarkup()}");
        AnsiConsole.WriteLine();
    }

    /// <summary>
    /// Acquires the catalogue's packages and builds the concept list from their metadata — the
    /// languages each concept supports and the databases each member offers.
    /// </summary>
    /// <param name="engine">The templating engine over the CLI's store.</param>
    /// <param name="settings">The command settings — package and version overrides apply.</param>
    /// <param name="selection">The installed template set and the version of each of its packages.</param>
    /// <returns>The concept list the wizard and listing operate over, or null if the requested package is unavailable.</returns>
    static async Task<IReadOnlyList<ConceptTemplate>?> AcquireConcepts(TemplatingEngine engine, NewSettings settings, TemplateSelection selection)
    {
        if (NewTemplateSelection.PackageProblem(settings, selection, settings.Package) is { } problem)
        {
            ReportError(settings, "template package unavailable", problem);
            return null;
        }

        var templates = new List<DiscoveredTemplate>();
        foreach (var packageId in settings.Package is not null ? [settings.Package] : selection.Packages)
        {
            templates.AddRange(await engine.Acquire(packageId, NewTemplateSelection.VersionFor(selection, packageId), Environment.CurrentDirectory));
        }
        return ConceptTemplates.Build([.. templates.Where(template => NewTemplateSelection.IncludesTemplate(settings, selection, template))]);
    }

    static async Task<int> ListTemplates(NewSettings settings)
    {
        var engine = TemplateCatalogue.CreateEngine();
        var selection = await NewTemplateSelection.Select(settings);
        var concepts = await AcquireConcepts(engine, settings, selection);
        if (concepts is null)
        {
            return CouldNotRun;
        }

        if (settings.Format == "json")
        {
            OutputFormatter.WriteObject(OutputFormats.Json, new
            {
                packages = selection.Packages,
                version = selection.Version,
                templates = concepts.Select(concept => new
                {
                    shortName = concept.ShortName,
                    name = concept.Name,
                    description = concept.Description,
                    languages = concept.Languages,
                    databases = concept.DatabasesFor(concept.DefaultLanguage)
                })
            });
            return ExitCodes.Success;
        }

        if (settings.Format == "plain")
        {
            foreach (var concept in concepts)
            {
                Console.WriteLine($"{concept.ShortName}\t{concept.Name}\t{string.Join(',', concept.Languages)}\t{string.Join(',', concept.DatabasesFor(concept.DefaultLanguage))}");
            }
            return ExitCodes.Success;
        }

        var accent = OutputFormatter.Accent.ToMarkup();
        var muted = OutputFormatter.Muted.ToMarkup();
        var table = new Table()
            .Border(TableBorder.Simple)
            .BorderStyle(new Style(OutputFormatter.Muted))
            .AddColumn(new TableColumn($"[{accent}]Template[/]"))
            .AddColumn(new TableColumn($"[{accent}]Name[/]"))
            .AddColumn(new TableColumn($"[{accent}]Languages[/]"))
            .AddColumn(new TableColumn($"[{accent}]Databases[/]"));
        foreach (var concept in concepts)
        {
            table.AddRow(
                $"[bold]{concept.ShortName}[/]",
                concept.Name.EscapeMarkup(),
                string.Join(", ", concept.Languages),
                string.Join(", ", concept.DatabasesFor(concept.DefaultLanguage)));
        }

        AnsiConsole.WriteLine();
        AnsiConsole.Write(new Panel(table)
            .Header($"[{accent}] Available Templates [{muted}]({string.Join(", ", selection.Packages)} {selection.Version})[/] [/]")
            .Border(BoxBorder.Rounded)
            .BorderStyle(new Style(OutputFormatter.Accent))
            .Padding(1, 1));
        AnsiConsole.MarkupLine($"  [{muted}]Instantiate with[/] [bold]cratis new <template> --language csharp -n <Name>[/] — or just [bold]cratis new[/] for the wizard");
        AnsiConsole.WriteLine();
        return ExitCodes.Success;
    }

    static async Task<int> Instantiate(IReadOnlyList<string> rawTemplateArguments, NewSettings settings, CancellationToken cancellationToken)
    {
        // The language selects the template package and the template instantiated when none is
        // named; its template packages carry the per-language scaffolds.
        var language = LanguageSelection.Resolve(settings.Language!);
        if (language.Errors.Count > 0)
        {
            ReportError(settings, "invalid language selection", string.Join('\n', language.Errors));
            return CouldNotRun;
        }

        var engine = TemplateCatalogue.CreateEngine();
        var template = await FindTemplate(engine, settings, language);
        if (template is null)
        {
            return CouldNotRun;
        }

        if (settings.Parameters)
        {
            RenderParameters(settings, template);
            return ExitCodes.Success;
        }

        var bound = BindParameters(rawTemplateArguments, settings, template);
        if (bound is null)
        {
            return CouldNotRun;
        }

        var (inputs, scriptPolicy) = PrepareInputs(settings, template, bound);
        var (creation, actions) = await engine.Instantiate(template, inputs, scriptPolicy, cancellationToken);
        var aiUpdate = await UpdateAi(settings, creation);
        NewCreationOutput.Render(settings, new NewCreation(template, creation, actions, aiUpdate));
        return HasRequiredFailure(actions) ? CreationFailed : ExitCodes.Success;
    }

    static async Task<DiscoveredTemplate?> FindTemplate(TemplatingEngine engine, NewSettings settings, LanguageSelectionResult language)
    {
        var templates = await ResolveTemplates(engine, settings, language.PackageId!);
        if (templates is null)
        {
            return null;
        }
        var templateName = settings.Template ?? language.DefaultTemplate;

        // Concept resolution: language derivatives share the concept's short name, so the member
        // is selected through the concept's language map rather than by name alone.
        var concepts = ConceptTemplates.Build(templates);
        var memberLanguage = LanguageSelection.Normalize(settings.Language!)!;
        var template = ConceptTemplates.FindForLanguage(concepts, templateName, memberLanguage);
        if (template is null)
        {
            var available = ConceptTemplates.AvailableForLanguage(concepts, memberLanguage);
            ReportError(settings, "template not found", $"no template matching '{templateName}' was found for {memberLanguage}. Available: {(available.Count > 0 ? string.Join(", ", available) : "none")}.");
        }
        return template;
    }

    static Dictionary<string, string>? BindParameters(IReadOnlyList<string> rawTemplateArguments, NewSettings settings, DiscoveredTemplate template)
    {
        // Template parameters captured before CLI parsing (the framework drops unknown options)
        // plus anything passed after a '--' separator, which the framework does forward.
        var rawArguments = NewCommandArguments.Captured.Concat(rawTemplateArguments).ToArray();
        var binding = TemplateParameterBinder.Bind(template.Manifest, rawArguments);
        if (binding.Errors.Count > 0)
        {
            ReportError(settings, "invalid parameters", string.Join('\n', binding.Errors));
            return null;
        }

        // The --database selection becomes the template's Database parameter value, so templates
        // use it like any parameter — conditions, replacements and switch symbols.
        var selection = DatabaseSelection.Resolve(template.Manifest, settings.Database, binding.Values);
        if (selection.Errors.Count > 0)
        {
            ReportError(settings, "invalid database selection", string.Join('\n', selection.Errors));
            return null;
        }

        var bound = new Dictionary<string, string>(binding.Values, StringComparer.Ordinal);
        foreach (var (parameter, value) in selection.Merge)
        {
            bound[parameter] = value;
        }

        // The CLI runs the AI update itself right after creation, so templates that declare this
        // symbol must not also print their own "run cratis ai update" hint for the created project.
        if (!settings.DryRun && template.Manifest.Symbols.ContainsKey("SkipAiUpdateInstructions"))
        {
            bound["SkipAiUpdateInstructions"] = "true";
        }
        return bound;
    }

    static (InstantiationInputs Inputs, ScriptPolicy ScriptPolicy) PrepareInputs(NewSettings settings, DiscoveredTemplate template, Dictionary<string, string> bound)
    {
        var interactive = IsInteractive(settings);
        var values = TemplateParameterPrompts.PromptForMissing(template.Manifest, bound, interactive);

        var scriptPolicy = ParseScriptPolicy(settings, interactive);
        var inputs = new InstantiationInputs(
            settings.Name,
            settings.Output,
            values,
            settings.Baseline,
            settings.DryRun,
            settings.Force,
            NewExistingEntries.Admits);

        // Wire the engine's script-confirmation hook to the terminal — the engine never reads the console.
        PromptCallback.IsInteractive = interactive;
        PromptCallback.ConfirmAction = async (_, executable) => await AnsiConsole.ConfirmAsync(
            $"  Run post-action script '{executable}'?");
        return (inputs, scriptPolicy);
    }

    /// <summary>
    /// Finishing step: change into the created folder and synchronize its configured Cratis AI
    /// content there — the same work 'cratis ai update' does, so the project needs no follow-up
    /// command. A failure is reported and never discards the scaffold.
    /// </summary>
    /// <param name="settings">The command settings — a dry run skips the update.</param>
    /// <param name="creation">What was created.</param>
    /// <returns>The outcome of the update.</returns>
    static async Task<CreatedProjectAiUpdateResult> UpdateAi(NewSettings settings, InstantiationResult creation) =>
        settings.DryRun
            ? new CreatedProjectAiUpdateResult("skipped", [], "dry run — nothing was created.")
            : await Task.Run(() => CreatedProjectAiUpdate.Run(creation.OutputRoot, creation.CreatedFiles.Select(file => file.Path).ToHashSet(StringComparer.Ordinal), creation.KeptExisting ?? [], creation.CreatedFiles.Where(file => file.ReplacedExisting).Select(file => file.Path).ToHashSet(StringComparer.Ordinal)));

    /// <summary>
    /// A declined script is a deliberate, reported outcome — not a failure of the run. Unknown
    /// action ids and genuine failures of non-continueOnError actions fail the run.
    /// </summary>
    /// <param name="actions">The post action outcomes.</param>
    /// <returns>True when a required post action failed.</returns>
    static bool HasRequiredFailure(IReadOnlyList<PostActionResult> actions) =>
        actions.Any(action =>
            action.Outcome is PostActionOutcome.Failed or PostActionOutcome.Unknown
            && !action.Action.ContinueOnError);

    static bool IsInteractive(NewSettings settings) =>
        !settings.NoPrompts
        && !Console.IsInputRedirected
        && !Console.IsOutputRedirected
        && !GlobalSettings.IsAiAgentEnvironment();

    static string? FailureHeadline(Exception error) => error switch
    {
        TemplatePackageAcquisitionError => "could not acquire the template package",
        OutputDirectoryNotEmpty => "the output directory is not empty",
        InvalidTemplateManifest => "invalid template manifest",
        UnsupportedTemplateConstruct => "unsupported template construct",
        SymbolResolutionError => "symbol resolution failed",
        ExpressionEvaluationError => "expression evaluation failed",
        _ => null
    };

    async Task<int> Run(CommandContext context, NewSettings settings, CancellationToken cancellationToken)
    {
        try
        {
            if (string.Equals(settings.Template, "list", StringComparison.OrdinalIgnoreCase))
            {
                return await ListTemplates(settings);
            }

            return settings.Template is null && settings.Language is null
                ? await RunWizard(settings, cancellationToken)
                : await Instantiate(context.Remaining.Raw, settings, cancellationToken);
        }
        catch (Exception error) when (FailureHeadline(error) is { } headline)
        {
            ReportError(settings, headline, error.Message);
            return CouldNotRun;
        }
    }

    async Task<int> RunWizard(NewSettings settings, CancellationToken cancellationToken)
    {
        var engine = TemplateCatalogue.CreateEngine();
        var concepts = await AcquireConcepts(engine, settings, await NewTemplateSelection.Select(settings));
        if (concepts is null)
        {
            return CouldNotRun;
        }
        var interactive = IsInteractive(settings);

        var choice = NewWizard.Ask(concepts, interactive);
        if (choice is null)
        {
            return CouldNotRun;
        }

        var (_, concept, language, database) = choice.Value;
        settings.Template = concept.ShortName;
        settings.Language = language;
        if (database is not null)
        {
            settings.Database = database;
        }

        return await Instantiate([], settings, cancellationToken);
    }
}
