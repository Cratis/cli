// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_OriginContractsFiles;

public class when_splitting_a_value : Specification
{
    [Theory]
    [InlineData(@"C:\a b\X.csproj=C:\m.json", @"C:\a b\X.csproj", @"C:\m.json")]
    [InlineData("./a=b/X.csproj=./m.json", "./a=b/X.csproj", "./m.json")]
    [InlineData("./X.csproj=./a=b/m.json", "./X.csproj", "./a=b/m.json")]
    [InlineData("./X.CSPROJ=./m.json", "./X.CSPROJ", "./m.json")]
    public void should_separate_the_project_from_the_manifest(string value, string project, string manifest)
    {
        OriginContractsFiles.TrySplit(value, out var actualProject, out var actualManifest).ShouldBeTrue();
        (actualProject, actualManifest).ShouldEqual((project, manifest));
    }

    [Theory]
    [InlineData("./X.csproj")]
    [InlineData("./X=./m.json")]
    [InlineData("./X.csproj=")]
    public void should_refuse_an_incomplete_value(string value) =>
        OriginContractsFiles.TrySplit(value, out _, out _).ShouldBeFalse();
}
