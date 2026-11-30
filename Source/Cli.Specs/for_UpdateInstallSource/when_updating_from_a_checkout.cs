// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Xml.Linq;

namespace Cratis.Cli.for_UpdateInstallSource;

[Collection(CliSpecsCollection.Name)]
public class when_updating_from_a_checkout : Specification
{
    const string TargetVersion = "3.166.0-preview.2+build.7";
    DirectoryInfo _checkout = null!;
    string _previousDirectory = null!;
    ProcessStartInfo _launch = null!;
    XDocument _config = null!;

    void Establish()
    {
        _previousDirectory = Directory.GetCurrentDirectory();
        _checkout = Directory.CreateTempSubdirectory("cratis-checkout-");
        File.WriteAllText(
            Path.Combine(_checkout.FullName, "NuGet.Config"),
            "<configuration>" +
            "<packageSources><add key=\"checkout\" value=\"https://packages.example.invalid/v3/index.json\" /></packageSources>" +
            "<packageSourceMapping><packageSource key=\"checkout\"><package pattern=\"Cratis.Cli\" /></packageSource></packageSourceMapping>" +
            "</configuration>");
        Directory.SetCurrentDirectory(_checkout.FullName);
    }

    async Task Because() => await CliUpdate.RunDotNetToolUpdate(TargetVersion, startInfo =>
    {
        _launch = startInfo;
        var arguments = startInfo.ArgumentList;
        _config = XDocument.Load(arguments[arguments.IndexOf("--configfile") + 1]);
        return Task.FromResult<int?>(null);
    });

    [Fact] void should_pass_the_version_as_one_argument() => _launch.ArgumentList.ToArray().ShouldEqual(
        ["tool", "update", "-g", "Cratis.Cli", "--configfile", Path.Combine(_launch.WorkingDirectory, "NuGet.Config"), "--no-http-cache", "--version", TargetVersion]);

    [Fact]
    void should_use_only_the_official_source_with_signature_verification()
    {
        var sources = _config.Root!.Element("packageSources")!;
        sources.Elements().Select(source => source.Name.LocalName).ToArray().ShouldEqual(["clear", "add"]);
        sources.Element("add")!.Attribute("value")!.Value.ShouldEqual("https://api.nuget.org/v3/index.json");
        _config.Root.Element("packageSourceMapping").ShouldBeNull();
        _launch.Environment["DOTNET_NUGET_SIGNATURE_VERIFICATION"].ShouldEqual("true");
    }

    [Fact]
    void should_stage_outside_the_checkout_and_remove_the_staging_directory()
    {
        Path.GetRelativePath(_checkout.FullName, _launch.WorkingDirectory).StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal).ShouldBeTrue();
        Directory.Exists(_launch.WorkingDirectory).ShouldBeFalse();
    }

    void Destroy()
    {
        Directory.SetCurrentDirectory(_previousDirectory);
        _checkout.Delete(recursive: true);
    }
}
