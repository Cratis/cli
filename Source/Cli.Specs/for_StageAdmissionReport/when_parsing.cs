// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Cli.Commands.Run;

namespace Cratis.Cli.for_StageAdmissionReport;

public class when_parsing : Specification
{
    [Theory]
    [InlineData("{\"engine\":\"semantic\",\"entries\":[{\"status\":\"unsupported\",\"details\":\"STAGE-ESM-016: x\"},{\"status\":\"admitted\"}]}", 2, 1)]
    [InlineData("{\"engine\":\"semantic\",\"entries\":[]}", 0, 0)]
    public void should_read_a_semantic_report(string body, int entries, int unsupported)
    {
        var report = StageAdmissionReport.Parse(Encoding.UTF8.GetBytes(body));
        report.Count.ShouldEqual(entries);
        report.Count(entry => entry.IsUnsupported).ShouldEqual(unsupported);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("{\"engine\":\"eventmodel\",\"entries\":[]}")]
    [InlineData("{\"engine\":\"semantic\"}")]
    public void should_never_read_anything_else_as_admitted(string body) => StageAdmissionReport.Parse(Encoding.UTF8.GetBytes(body)).ShouldBeNull();
}
