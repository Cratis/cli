// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Cratis.Cli.for_ArcScreenplayGeneration.given;

static class AnApplicationWithAMarkedScenario
{
    internal const string Name = "Library";
    internal const string MarkedValue = "invented-fixture-data";

#pragma warning disable MA0136 // Roslyn accepts either line ending in the fixture source.
    const string Application = """
        namespace Library.Projects.Registration;

        [Cratis.Chronicle.Events.EventType]
        public record ProjectRegistered(string Name);

        [Cratis.Arc.Commands.ModelBound.Command]
        public record RegisterProject(
            [property: Cratis.Chronicle.Keys.Key] string Id,
            [property: Cratis.Chronicle.Compliance.GDPR.PII] string Name)
        {
            public ProjectRegistered Handle() => new(Name);
        }
        """;

    const string Scenario = $$"""
        using System.Threading.Tasks;
        using Cratis.Arc.Testing.Commands;
        using Cratis.Chronicle.Testing.EventSequences;
        using Xunit;

        namespace Library.Projects.Registration.when_registering;

        public class and_the_name_is_invalid
        {
            readonly CommandScenario<RegisterProject> _scenario = new();
            Result _result = null!;

            async Task Because() => _result = await _scenario.Execute(new RegisterProject("project", "{{MarkedValue}}"));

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

    internal static LoadedCompilation Load()
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))
            .Split(Path.PathSeparator)
            .Select(assembly => MetadataReference.CreateFromFile(assembly));
        var compilation = CSharpCompilation.Create(
            Name,
            [
                CSharpSyntaxTree.ParseText(Application, path: "Library/Projects/Registration/Registration.cs"),
                CSharpSyntaxTree.ParseText(Scenario, path: "Library/Projects/Registration/when_registering/and_the_name_is_invalid.cs"),
                CSharpSyntaxTree.ParseText(ApplicationAttributes, path: "Library/Testing/ApplicationAttributes.cs"),
                CSharpSyntaxTree.ParseText(TestingSurface, path: "Library/Testing/TestingSurface.cs")
            ],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        return new([compilation], [Name], []);
    }
}
