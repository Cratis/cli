// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Cratis.Cli.for_ArcScreenplayGeneration.given;

static class AnApplicationWithAMarkedScenario
{
    internal const string Name = "Library";
    internal const string MarkedValue = "invented-fixture-data";
    internal const string MarkedUuid = "f5a0c7ef-2e5f-4c4d-8d25-62b477b75f4e";

#pragma warning disable MA0136 // Roslyn accepts either line ending in the fixture source.
    const string Application = """
        using System;

        namespace Library.Projects.Registration;

        [Cratis.Chronicle.Events.EventType]
        public record ProjectRegistered(VALUE_TYPE Name);

        [Cratis.Arc.Commands.ModelBound.Command]
        public record RegisterProject(
            [property: Cratis.Chronicle.Keys.Key] string Id,
            [property: Cratis.Chronicle.Compliance.GDPR.PII] VALUE_TYPE Name)
        {
            public ProjectRegistered Handle() => new(Name);
        }
        """;

    const string Scenario = """
        using System;
        using System.Threading.Tasks;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Chronicle.Testing.EventSequences;
        using Xunit;

        namespace Library.Projects.Registration.when_registering;

        public class and_the_name_is_invalid
        {
            readonly CommandScenario<RegisterProject> _scenario = new();
            Result _result = null!;

            async Task Because() => _result = await _scenario.Execute(new RegisterProject("project", MARKED_VALUE_EXPRESSION));

            [Fact] void should_reject() => _result.ShouldHaveValidationErrors();
        }
        """;

    const string ApplicationAttributes = """
        namespace Cratis.Arc.Commands.ModelBound { public class CommandAttribute : System.Attribute; }
        namespace Cratis.Chronicle.Events { public class EventTypeAttribute : System.Attribute; }
        namespace Cratis.Chronicle.Keys { public class KeyAttribute : System.Attribute; }
        namespace Cratis.Chronicle.Compliance.GDPR { public class PIIAttribute : System.Attribute; }
        """;

    const string TestingSurface = """
        using System.Threading.Tasks;

        namespace Cratis.Arc.Testing.Commands
        {
            public class CommandScenario<TCommand>
            {
                public Task<CommandResult> Execute(TCommand command) => Task.FromResult(new CommandResult());
            }

            public class Result;
            public class CommandResult : Result;
        }

        namespace Cratis.Chronicle.Testing.EventSequences
        {
            public static class EventSequenceShouldExtensions
            {
                public static void ShouldHaveValidationErrors(this Cratis.Arc.Testing.Commands.Result result) { }
            }
        }
        """;

#pragma warning restore MA0136

    internal static LoadedCompilation Load(bool useUuid)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))
            .Split(Path.PathSeparator)
            .Select(assembly => MetadataReference.CreateFromFile(assembly));
        var application = Application.Replace("VALUE_TYPE", useUuid ? "Guid" : "string", StringComparison.Ordinal);
        var expression = useUuid ? $"Guid.Parse(\"{MarkedUuid}\")" : $"\"{MarkedValue}\"";
        var scenario = Scenario.Replace("MARKED_VALUE_EXPRESSION", expression, StringComparison.Ordinal);
        var compilation = CSharpCompilation.Create(
            Name,
            [
                CSharpSyntaxTree.ParseText(application, path: "Library/Projects/Registration/Registration.cs"),
                CSharpSyntaxTree.ParseText(scenario, path: "Library/Projects/Registration/when_registering/and_the_name_is_invalid.cs"),
                CSharpSyntaxTree.ParseText(ApplicationAttributes, path: "Library/Testing/ApplicationAttributes.cs"),
                CSharpSyntaxTree.ParseText(TestingSurface, path: "Library/Testing/TestingSurface.cs")
            ],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        return new([compilation], [Name], []);
    }
}
