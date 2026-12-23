// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Globalization;
using Cratis.Affected;

namespace Cratis.Cli.Commands.Affected.for_XunitV3Execution.given;

public class a_script_runner : Specification
{
#pragma warning disable MA0136 // The repository checks out LF line endings, and these specs require a Unix shell.
    const string JsonReporterHelp = """
          -culture <option>                  : run tests under the given culture (v3 assemblies only)
                                             : note: when running a v1/v2 assembly, the culture option will be ignored
                                             :   default   - run with default operating system culture
                                             :   invariant - run with the invariant culture
                                             :   (string)  - run with the given culture (i.e., 'en-US')
          -maxThreads <option>               : maximum thread count for collection parallelization
                                             :   default   - run with default (1 thread per CPU thread)
                                             :   unlimited - run with unbounded thread count
                                             :   (integer) - use exactly this many threads (e.g., '2' = 2 threads)
                                             :   (float)x  - use a multiple of CPU threads (e.g., '2.0x' = 2.0 * the number of CPU threads)

        Runner reporters (optional, choose only one)

          -reporter <option> : choose a reporter
                             :   default  - show standard progress messages
                             :   json     - show full progress messages in JSON [implies '-noLogo']
                             :   quiet    - only show failure messages
                             :   silent   - do not show any messages [implies '-noLogo']
                             :   teamCity - TeamCity CI support
                             :   verbose  - show verbose progress messages

          The following reporters will be automatically enabled in the appropriate environment.
          An automatically enabled reporter will override a manually selected reporter.
            Note: You can disable auto-enabled reporters by specifying the '-noAutoReporters' switch

            * AppVeyor CI support
            * Azure DevOps/VSTS CI support
            * TeamCity CI support
        """;
#pragma warning restore MA0136

    string _directory = null!;
    string _script = null!;
    StringWriter _output = null!;
    StringWriter _error = null!;

    public static bool NonWindows => !OperatingSystem.IsWindows();

    protected string Output => _output.ToString();
    protected string Error => _error.ToString();
    protected string DirectoryPath => _directory;
    protected virtual SpecHangLimits HangLimits => new(TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(5));

    void Establish()
    {
        _directory = Directory.CreateTempSubdirectory().FullName;
        _script = Path.Combine(_directory, "runner.sh");
        _output = new StringWriter(CultureInfo.InvariantCulture);
        _error = new StringWriter(CultureInfo.InvariantCulture);
    }

    protected async Task<int> RunAsync(string script, bool supportsJson = true, string additionalHelp = "", CancellationToken cancellationToken = default)
    {
        var help = supportsJson ? JsonReporterHelp : string.Empty;
#pragma warning disable MA0136 // The repository checks out LF line endings, and these specs require a Unix shell.
        await File.WriteAllTextAsync(_script, $$"""
            if [ "$1" = '-?' ]; then
              cat <<'END_HELP'
            {{help}}
            {{additionalHelp}}

            Result format (optional, choose one or more)
            END_HELP
              exit 2
            fi
            {{script}}
            """);
#pragma warning restore MA0136
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        var execution = new XunitV3Execution(HangLimits, TimeProvider.System, _output, _error);
        return await execution.RunAsync(new("Fixture.csproj", _script), ["/bin/sh", _script], deadline.Token);
    }

    protected static async Task<bool> ChildWentAway(int pid)
    {
        try
        {
            using var child = Process.GetProcessById(pid);
            await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(2));
            return true;
        }
        catch (ArgumentException)
        {
            return true;
        }
        catch (TimeoutException)
        {
            using var child = Process.GetProcessById(pid);
            child.Kill();
            return false;
        }
    }

    void Destroy()
    {
        _output.Dispose();
        _error.Dispose();
        Directory.Delete(_directory, recursive: true);
    }
}
