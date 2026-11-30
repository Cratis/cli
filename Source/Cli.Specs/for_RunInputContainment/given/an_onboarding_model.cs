// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.for_RunInputContainment.given;

public class an_onboarding_model : for_RunCommand.given.an_authenticated_model
{
    protected const string Terms = "# Terms at staging";
    protected string _outside;
    protected string _sentinel;

    async Task Establish()
    {
        _outside = Directory.CreateDirectory(_folder + "-other").FullName;
        _sentinel = Path.Combine(_outside, "terms.md");
        await File.WriteAllTextAsync(_sentinel, "outside contents");
        await CreateEnvironment();
    }

    protected static string Onboarding(string document) =>
        "domain Invoicing\n\nauthentication\n  provider GitHub\n\n" +
        "persona Admin\n  description \"Runs the application\"\n  goal \"Run the application\"\n\n" +
        "onboarding\n  signup open creates tenant\n  invite tenant as Admin\n  legal terms\n" +
        $"    file {document}\n";

    protected Task UseLegalDocument(string document, CancellationToken cancellationToken = default) =>
        File.WriteAllTextAsync(Path.Combine(_folder, "invoicing.play"), Onboarding(document), cancellationToken);

    protected static async Task CreateLink(string path, string target, bool directory, CancellationToken cancellationToken)
    {
        if (directory && !OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(path, target);
            return;
        }

        var windows = OperatingSystem.IsWindows();
        var start = new ProcessStartInfo(windows ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : "/bin/ln") { UseShellExecute = false };
        foreach (var argument in windows ? new[] { "/D", "/C", "mklink", directory ? "/J" : "/H", path, target } : [target, path])
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        await process.WaitForExitAsync(cancellationToken);
        process.ExitCode.ShouldEqual(0);
    }

    protected void RecordDocker(string script)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.WriteAllText(Path.Combine(_tools, "docker"), $"#!/bin/sh\nprintf '%s\\n' \"$@\" >> '{_dockerArguments}'\n{script}\n");
        }
    }
}
