// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;

namespace Cratis.Cli.for_GenerateScreenplayCommand.when_generating;

[Collection(CliSpecsCollection.Name)]
[PerFactSpecificationLifecycle]
public class and_printing_a_json_report : given.a_generate_screenplay_command_with_a_report_on_standard_output
{
    [Theory]
    [InlineData(OutputFormats.Json, false, false)]
    [InlineData(OutputFormats.JsonCompact, false, true)]
    [InlineData(OutputFormats.Json, true, false)]
    public async Task should_print_only_the_canonical_bytes_and_write_the_screenplay(string format, bool quiet, bool saveReport)
    {
        var report = Report([.. "{\"schema\":\"0.3\",\"value\":\"æ\"}"u8]);
        _settings.Output = format;
        _settings.Quiet = quiet;
        _settings.ReportFile = saveReport ? _reportPath : null;
        GenerateWith(report);

        _settings.Validate().Successful.ShouldBeTrue();
        (await Execute()).ShouldEqual(ExitCodes.Success);

        _standardOutput.ToArray().ShouldEqual([.. report.CanonicalBytes]);
        _consoleOutput.ToString().ShouldBeEmpty();
        (await File.ReadAllBytesAsync(Path.Combine(_folder, _settings.File!), TestContext.Current.CancellationToken)).ShouldEqual(Encoding.UTF8.GetBytes(GeneratedSource));
        if (saveReport)
        {
            (await File.ReadAllBytesAsync(_reportPath, TestContext.Current.CancellationToken)).ShouldEqual([.. report.CanonicalBytes]);
        }
    }
}
