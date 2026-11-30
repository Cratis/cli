// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay;

namespace Cratis.Cli.for_RunInputContainment;

[Collection(CliSpecsCollection.Name)]
public class when_docker_starts_after_a_legal_document_is_staged : given.an_onboarding_model
{
    string _source;
    string _record;
    RunStackPlan _plan;
    DirectoryInfo _run;

    void Establish()
    {
        _source = Path.Combine(_folder, "terms.md");
        File.WriteAllText(_source, Terms);
        _record = Path.Combine(_tools, "mounted-terms");
        _run = RunStackFiles.CreateRunDirectory();
        var application = new ScreenplayCompiler().Compile(Onboarding("terms.md")).Value!;
        var environment = new RunEnvironment("development", true, new Dictionary<string, string>(), [], _folder);
        var input = new RunStackInput(application, environment, new(), _folder, _run.FullName, "cratis-stage-ab12cd34", _outside, new("spec", "key", "pub"), null);
        var planned = RunStackPlanner.Plan(input);
        _plan = planned with { Containers = [planned.Containers.Single(container => container.Role == "ante")] };
        RecordDocker(
            $"if [ \"$1 $2\" = 'network create' ]; then printf 'updated model terms' > '{_source}'; fi\n" +
            "for arg in \"$@\"; do\n  case \"$arg\" in\n" +
            $$"""    *:/run/cratis/legal/terms.md:ro) /bin/cat "${arg%:/run/cratis/legal/terms.md:ro}" > '{{_record}}' ;;""" +
            "\n  esac\ndone");
    }

    async Task Because()
    {
        if (OperatingSystem.IsWindows()) return;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var (host, _) = await RunStackHost.Prepare(_plan, _run.FullName, deadline.Token);
        try
        {
            host!.Start(verbose: false, capture: true).ShouldBeTrue();
            await host.WaitForAnyExit(deadline.Token).WaitAsync(deadline.Token);
        }
        finally
        {
            await host!.Stop(null);
        }
    }

    [Unix.Fact] void should_mount_the_staged_content_read_only_after_the_source_changes()
    {
        DockerArguments.ShouldContain($"{Path.Combine(_run.FullName, "ante", "legal", "terms.md")}:/run/cratis/legal/terms.md:ro");
        File.ReadAllText(_source).ShouldEqual("updated model terms");
        File.ReadAllText(_record).ShouldEqual(Terms);
    }

    void Destroy() => RunStackFiles.Delete(_run.FullName);
}
