// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;

namespace Cratis.Cli.for_UpdateInstallSource;

[Collection(CliSpecsCollection.Name)]
public class when_updating_from_a_checkout : Specification
{
    const string TargetVersion = "3.166.0-preview.2+build.7";
    const string DotNetHostPath = "DOTNET_HOST_PATH";
    const string ToolHome = "DOTNET_CLI_HOME";
    DirectoryInfo _root = null!;
    DirectoryInfo _checkout = null!;
    string _previousDirectory = null!;
    string? _previousPath;
    string? _previousHost;
    string? _previousHome;
    string _dotnet = null!;
    string _home = null!;
    ProcessStartInfo _launch = null!;
    ProcessStartInfo _listLaunch = null!;
    UnixFileMode _mode;
    string _stagedSdkSettings = null!;
    string _listedSdkSettings = null!;
    XDocument _config = null!;

    void Establish()
    {
        _previousDirectory = Directory.GetCurrentDirectory();
        _previousPath = Environment.GetEnvironmentVariable("PATH");
        _previousHost = Environment.GetEnvironmentVariable(DotNetHostPath);
        _previousHome = Environment.GetEnvironmentVariable(ToolHome);
        _root = Directory.CreateTempSubdirectory("cratis-checkout-");
        _checkout = _root.CreateSubdirectory("checkout");
        var name = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        _dotnet = Path.Combine(_root.CreateSubdirectory("sdk").FullName, name);
        var checkoutDotNet = Path.Combine(_checkout.FullName, name);
        MakeExecutable(_dotnet);
        MakeExecutable(checkoutDotNet);
        _home = _root.CreateSubdirectory("home").FullName;
        var tools = Directory.CreateDirectory(Path.Combine(_home, ".dotnet", "tools"));
        var shim = Path.Combine(tools.FullName, OperatingSystem.IsWindows() ? "cratis.exe" : "cratis");
        MakeExecutable(shim);
        File.WriteAllText(
            Path.Combine(_checkout.FullName, "NuGet.Config"),
            "<configuration>" +
            "<packageSources><add key=\"checkout\" value=\"https://packages.example.invalid/v3/index.json\" /></packageSources>" +
            "<packageSourceMapping><packageSource key=\"checkout\"><package pattern=\"Cratis.Cli\" /></packageSource></packageSourceMapping>" +
            "</configuration>");
        Directory.SetCurrentDirectory(_checkout.FullName);
        Environment.SetEnvironmentVariable("PATH", string.Join(Path.PathSeparator, "", ".", Directory.GetCurrentDirectory(), Path.GetDirectoryName(_dotnet)));
        Environment.SetEnvironmentVariable(DotNetHostPath, checkoutDotNet);
        Environment.SetEnvironmentVariable(ToolHome, "relative-home");
    }

    async Task Because()
    {
        var tools = Path.Combine(_home, ".dotnet", "tools");
        var installHome = CliUpdate.GetGlobalToolsHome(Path.Combine(tools, OperatingSystem.IsWindows() ? "cratis.exe" : "cratis"));
        await CliUpdate.RunDotNetToolUpdate(TargetVersion, installHome, async startInfo =>
        {
            _launch = startInfo;
            var arguments = startInfo.ArgumentList;
            _config = XDocument.Load(arguments[arguments.IndexOf("--configfile") + 1]);
            _stagedSdkSettings = await File.ReadAllTextAsync(Path.Combine(startInfo.WorkingDirectory, "global.json"), TestContext.Current.CancellationToken);
            if (!OperatingSystem.IsWindows())
            {
                _mode = File.GetUnixFileMode(startInfo.WorkingDirectory);
            }

            return null;
        });
        await CliUpdate.GetInstalledVersion(CliUpdateStrategy.DotNetTool, installHome, async (startInfo, cancellationToken) =>
        {
            _listLaunch = startInfo;
            _listedSdkSettings = await File.ReadAllTextAsync(Path.Combine(startInfo.WorkingDirectory, "global.json"), cancellationToken);
            return "cratis.cli  3.165.3  cratis";
        });
    }

    [Fact]
    void should_use_the_absolute_sdk_host_outside_the_checkout()
    {
        _launch.FileName.ShouldEqual(_dotnet);
        _listLaunch.FileName.ShouldEqual(_dotnet);
    }

    [Fact]
    void should_target_the_home_that_supplied_the_running_tool_for_both_commands()
    {
        _launch.Environment[ToolHome].ShouldEqual(_home);
        _listLaunch.Environment[ToolHome].ShouldEqual(_home);
    }

    [Fact]
    void should_stop_the_sdk_settings_search_in_both_staging_directories()
    {
        using var updateSettings = JsonDocument.Parse(_stagedSdkSettings);
        using var listSettings = JsonDocument.Parse(_listedSdkSettings);
        updateSettings.RootElement.EnumerateObject().Any().ShouldBeFalse();
        listSettings.RootElement.EnumerateObject().Any().ShouldBeFalse();
    }

    [Fact] void should_pass_the_version_as_one_argument() => _launch.ArgumentList.ToArray().ShouldEqual(
        ["tool", "update", "-g", "Cratis.Cli", "--configfile", Path.Combine(_launch.WorkingDirectory, "NuGet.Config"), "--no-http-cache", "--version", TargetVersion]);

    [Theory]
    [InlineData("1.2", "1.2.0")]
    [InlineData("1.2.3.4", "1.2.3.4")]
    async Task should_accept_nuget_versions(string version, string expected)
    {
        var exitCode = await CliUpdate.RunDotNetToolUpdate(version, _home, startInfo =>
        {
            startInfo.ArgumentList[^1].ShouldEqual(expected);
            return Task.FromResult<int?>(null);
        });
        exitCode.ShouldBeNull();
    }

    [Fact]
    void should_use_only_the_official_source_with_signature_verification()
    {
        var sources = _config.Root!.Element("packageSources")!;
        sources.Elements().Select(source => source.Name.LocalName).ToArray().ShouldEqual(["clear", "add"]);
        sources.Element("add")!.Attribute("value")!.Value.ShouldEqual("https://api.nuget.org/v3/index.json");
        var mapping = _config.Root.Element("packageSourceMapping")!;
        mapping.Elements().Select(element => element.Name.LocalName).ToArray().ShouldEqual(["clear", "packageSource"]);
        var source = mapping.Element("packageSource")!;
        source.Attribute("key")!.Value.ShouldEqual(sources.Element("add")!.Attribute("key")!.Value);
        source.Elements("package").Select(package => package.Attribute("pattern")!.Value).ToArray().ShouldEqual(["*"]);
        _launch.Environment["DOTNET_NUGET_SIGNATURE_VERIFICATION"].ShouldEqual("true");
    }

    [Fact]
    void should_stage_outside_the_checkout_and_remove_the_staging_directory()
    {
        Path.GetRelativePath(_checkout.FullName, _launch.WorkingDirectory).StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal).ShouldBeTrue();
        Directory.Exists(_launch.WorkingDirectory).ShouldBeFalse();
        Directory.Exists(_listLaunch.WorkingDirectory).ShouldBeFalse();
    }

    [Fact]
    void should_stage_in_private_user_local_data()
    {
        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Path.GetFullPath(Path.Combine(localData, "Cratis")).ShouldEqual(Path.GetDirectoryName(_launch.WorkingDirectory));
        if (!OperatingSystem.IsWindows())
        {
            _mode.ShouldEqual(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    void Destroy()
    {
        Directory.SetCurrentDirectory(_previousDirectory);
        Environment.SetEnvironmentVariable("PATH", _previousPath);
        Environment.SetEnvironmentVariable(DotNetHostPath, _previousHost);
        Environment.SetEnvironmentVariable(ToolHome, _previousHome);
        _root.Delete(recursive: true);
    }

    static void MakeExecutable(string path)
    {
        File.WriteAllText(path, string.Empty);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }
}
