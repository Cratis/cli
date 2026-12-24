// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Xml.Linq;
using Cratis.Affected;

namespace Cratis.Cli.Commands.Affected.for_XunitV3Execution;

public class when_a_regular_xunit_run_passes : Specification
{
    const string PassingMethod = "should_accept_defaults";

    string _directory = null!;
    string _trx = null!;
    string _output = null!;
    int _exitCode;

    void Establish()
    {
        _directory = Directory.CreateTempSubdirectory().FullName;
        _trx = Path.Combine(_directory, "result.trx");
    }

    async Task Because()
    {
        var assembly = typeof(when_a_regular_xunit_run_passes).Assembly.Location;
        await using var output = new StringWriter(CultureInfo.InvariantCulture);
        await using var error = new StringWriter(CultureInfo.InvariantCulture);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var execution = new XunitV3Execution(new(TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(5)), TimeProvider.System, output, error);
        _exitCode = await execution.RunAsync(new("Fixture.csproj", assembly),
            ["dotnet", assembly, "-method", $"{typeof(for_AffectedRunSettings.when_validating_watchdog_options).FullName}.{PassingMethod}", "-result-trx", _trx],
            deadline.Token);
        _output = output.ToString();
    }

    [Fact] void should_pass() => _exitCode.ShouldEqual(0);
    [Fact] void should_write_the_requested_test_result() => XDocument.Load(_trx).Descendants()
        .Any(element => element.Name.LocalName == "TestMethod" && element.Attribute("name")?.Value == PassingMethod)
        .ShouldBeTrue();
    [Fact] void should_show_a_readable_assembly_summary() => _output.ShouldContain("Finished:    Cratis.Cli.Specs (total: 1, failed: 0");
    [Fact] void should_not_print_reporter_json() => _output.ShouldNotContain("$type");

    void Destroy() => Directory.Delete(_directory, recursive: true);
}
