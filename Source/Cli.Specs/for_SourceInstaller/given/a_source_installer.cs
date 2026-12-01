// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.for_SourceInstaller.given;

/// <summary>Runs the repository install script against shell shims standing in for dotnet and cratis.</summary>
public class a_source_installer : Specification
{
    protected string _folder = null!;
    protected int _exitCode;

    public static bool NonWindows => !OperatingSystem.IsWindows();

    protected IReadOnlyList<string> Calls => File.Exists(Path.Combine(_folder, "calls")) ? File.ReadAllLines(Path.Combine(_folder, "calls")) : [];

    void Establish()
    {
        _folder = Path.Combine(Path.GetTempPath(), "cratis-source-install-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_folder, "bin"));
        Directory.CreateDirectory(Path.Combine(_folder, "tmp"));
    }

    protected void Shim(string name, string body)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var path = Path.Combine(_folder, "bin", name);
        File.WriteAllText(path, $"#!/bin/sh\necho \"{name} $*\" >> '{_folder}/calls'\n{body}\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    protected void FakeDotnet(string toolBody)
    {
        // pack writes a package named after the requested version suffix into the -o directory.
        string[] script =
        [
            "case \"$1\" in",
            "pack)",
            "  while [ $# -gt 0 ]; do",
            "    case \"$1\" in",
            "      -o) out=\"$2\" ;;",
            "      -p:VersionSuffix=*) suffix=\"${1#-p:VersionSuffix=}\" ;;",
            "    esac",
            "    shift",
            "  done",
            "  : > \"$out/Cratis.Cli.1.0.0-$suffix.nupkg\"",
            "  : > \"$out/Cratis.Cli.1.0.0-$suffix.snupkg\" ;;",
            "tool)",
            "  " + toolBody + " ;;",
            "esac"
        ];
        Shim("dotnet", string.Join('\n', script));
        Shim("cratis", "exit 0");
    }

    protected void RunInstaller()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "install.sh")))
        {
            root = Path.GetDirectoryName(root)!;
        }

        var startInfo = new ProcessStartInfo("bash", [Path.Combine(root, "install.sh")]) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        startInfo.Environment["PATH"] = Path.Combine(_folder, "bin") + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        startInfo.Environment["TMPDIR"] = Path.Combine(_folder, "tmp");
        using var process = Process.Start(startInfo)!;
        process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        _exitCode = process.ExitCode;
    }

    void Destroy() => Directory.Delete(_folder, recursive: true);
}
