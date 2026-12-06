// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_UpdateInstallSource;

public class when_matching_the_running_installation : Specification
{
    static string Shim => OperatingSystem.IsWindows() ? "cratis.exe" : "cratis";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_accept_a_relocated_dotnet_directory(bool runningPathUsesLink)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating symbolic links on Windows requires elevated privileges.");
        var root = Directory.CreateTempSubdirectory("cratis-install-");
        try
        {
            var home = root.CreateSubdirectory("home");
            var disk = root.CreateSubdirectory("disk");
            var diskLink = Directory.CreateSymbolicLink(Path.Combine(root.FullName, "disk-link"), disk.FullName);
            var relocated = disk.CreateSubdirectory("relocated");
            var tools = relocated.CreateSubdirectory("tools");
            File.WriteAllText(Path.Combine(tools.FullName, Shim), string.Empty);
            var dotnet = Directory.CreateSymbolicLink(Path.Combine(home.FullName, ".dotnet"), Path.Combine(diskLink.FullName, relocated.Name));
            var executable = runningPathUsesLink ? Path.Combine(dotnet.FullName, "tools", Shim) : Path.Combine(tools.FullName, Shim);

            CliUpdate.GetGlobalToolsHome(executable, home.FullName).ShouldEqual(home.FullName);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_reject_a_shim_link_between_the_tools_directory_and_another_directory(bool linkIsInTools)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Creating symbolic links on Windows requires elevated privileges.");
        var home = Directory.CreateTempSubdirectory("cratis-install-");
        try
        {
            var tools = home.CreateSubdirectory(Path.Combine(".dotnet", "tools"));
            var checkout = home.CreateSubdirectory("checkout");
            var link = Path.Combine(linkIsInTools ? tools.FullName : checkout.FullName, Shim);
            var target = Path.Combine(linkIsInTools ? checkout.FullName : tools.FullName, Shim);
            File.WriteAllText(target, string.Empty);
            File.CreateSymbolicLink(link, target);

            CliUpdate.GetGlobalToolsHome(link, home.FullName).ShouldBeNull();
        }
        finally
        {
            home.Delete(recursive: true);
        }
    }

    [Fact]
    void should_reject_a_regular_executable_outside_the_global_tools_directory()
    {
        var home = Directory.CreateTempSubdirectory("cratis-install-");
        try
        {
            var tools = home.CreateSubdirectory(Path.Combine(".dotnet", "tools"));
            File.WriteAllText(Path.Combine(tools.FullName, Shim), string.Empty);
            var executable = Path.Combine(home.FullName, Shim);
            File.WriteAllText(executable, string.Empty);

            CliUpdate.GetGlobalToolsHome(executable, home.FullName).ShouldBeNull();
        }
        finally
        {
            home.Delete(recursive: true);
        }
    }

    [Fact]
    async Task should_not_launch_the_updater_without_a_matched_installation()
    {
        var exitCode = await CliUpdate.RunDotNetToolUpdate("1.2.3", null, _ => throw new InvalidOperationException("Unexpected process launch"));
        exitCode.ShouldEqual(ExitCodes.NotFound);
    }
}
