// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_CliUpdate;

public class when_detecting_windows_package_ownership : Specification
{
    const string UserScopeWingetPath = @"C:\Users\me\AppData\Local\Microsoft\WinGet\Packages\Cratis.Cli_Microsoft.Winget.Source_8wekyb3d8bbwe\cratis.exe";
    const string SingleFileExtractionDirectory = @"C:\Users\me\AppData\Local\Temp\.net\cratis\hash\";

    [Theory]
    [InlineData(UserScopeWingetPath)]
    [InlineData(@"C:\Program Files\WinGet\Packages\Cratis.Cli_Microsoft.Winget.Source_8wekyb3d8bbwe\cratis.exe")]
    void should_detect_winget_for_a_portable_install(string processPath) =>
        DetectOnWindows(processPath).ShouldEqual(CliUpdateStrategy.Winget);

    [Theory]
    [InlineData(@"D:\tools\choco\lib\cratis\tools\cratis.exe", @"D:\tools\choco")]
    [InlineData(@"C:\ProgramData\chocolatey\lib\cratis\tools\cratis.exe", null)]
    [InlineData("D:/tools/choco/lib/cratis/tools/cratis.exe", @"D:\tools\choco\")]
    void should_detect_chocolatey_under_its_install_root(string processPath, string? chocolateyInstall) =>
        DetectOnWindows(processPath, chocolateyInstall).ShouldEqual(CliUpdateStrategy.Chocolatey);

    [Theory]
    [InlineData(@"C:\Program Files\WinGet\Packages\Other.Cli_x\cratis.exe")]
    [InlineData(@"C:\ProgramData\chocolatey\lib\cratis\tools\WinGet\Packages\Cratis.Cli_x\cratis.exe")]
    [InlineData(@"C:\bin\cratis.exe")]
    void should_fall_back_to_manual_without_a_unique_owner(string processPath) =>
        DetectOnWindows(processPath).ShouldEqual(CliUpdateStrategy.Manual);

    [Fact]
    void should_not_claim_a_chocolatey_layout_outside_the_configured_root() =>
        DetectOnWindows(@"C:\ProgramData\chocolatey\lib\cratis\tools\cratis.exe", @"D:\tools\choco").ShouldEqual(CliUpdateStrategy.Manual);

    [Fact]
    void should_keep_dotnet_tool_detection_first() =>
        DetectOnWindows(@"C:\Users\me\.dotnet\tools\cratis.exe").ShouldEqual(CliUpdateStrategy.DotNetTool);

    [Fact]
    void should_ignore_windows_package_paths_off_windows() =>
        CliUpdate.DetectStrategy(
            UserScopeWingetPath,
            SingleFileExtractionDirectory,
            isNativeBuild: true,
            isMacOS: false,
            isLinux: true,
            isWindows: false).ShouldEqual(CliUpdateStrategy.ManualLinux);

    static CliUpdateStrategy DetectOnWindows(string processPath, string? chocolateyInstall = null) =>
        CliUpdate.DetectStrategy(
            processPath,
            SingleFileExtractionDirectory,
            isNativeBuild: true,
            isMacOS: false,
            isLinux: false,
            isWindows: true,
            chocolateyInstall: chocolateyInstall);
}
