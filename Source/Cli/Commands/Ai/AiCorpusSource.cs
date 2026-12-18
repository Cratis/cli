// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;

namespace Cratis.Cli.Commands.Ai;

/// <summary>Obtains the canonical AI repository when a local checkout was not supplied.</summary>
public static class AiCorpusSource
{
    const string Repository = "https://github.com/Cratis/AI.git";

    /// <summary>
    /// Variables that point Git at another repository or object store. Inherited from a caller (for example a
    /// Git hook or alias), they would override -C and redirect the download or the checkout inspection.
    /// Configuration passed through GIT_CONFIG_COUNT or GIT_CONFIG_PARAMETERS is kept: it can carry credentials
    /// such as http.extraHeader, and the -c options given here take precedence over it.
    /// </summary>
    static readonly string[] _repositoryEnvironment =
    [
        "GIT_ALTERNATE_OBJECT_DIRECTORIES",
        "GIT_CEILING_DIRECTORIES",
        "GIT_COMMON_DIR",
        "GIT_DEFAULT_HASH",
        "GIT_DIR",
        "GIT_GRAFT_FILE",
        "GIT_IMPLICIT_WORK_TREE",
        "GIT_INDEX_FILE",
        "GIT_NAMESPACE",
        "GIT_NO_REPLACE_OBJECTS",
        "GIT_OBJECT_DIRECTORY",
        "GIT_PREFIX",
        "GIT_REPLACE_REF_BASE",
        "GIT_SHALLOW_FILE",
        "GIT_WORK_TREE",
    ];

    /// <summary>
    /// Resolves the corpus to read: the given local checkout when there is one, otherwise a fresh download.
    /// </summary>
    /// <param name="given">A local checkout supplied through <c language="csharp">--source</c> or <c language="csharp">CRATIS_AI_SOURCE</c>, if any.</param>
    /// <returns>The corpus. Dispose it when finished so a downloaded copy does not outlive the run.</returns>
    /// <exception cref="InvalidOperationException">Thrown when a download is needed and Git cannot start or clone the corpus.</exception>
    public static AiCorpus Resolve(string? given) => Resolve(given, Download);

    /// <summary>Clones the current default branch into a temporary directory.</summary>
    /// <returns>The temporary checkout path. The caller owns it and should delete it, or use <see cref="Resolve(string?)"/>.</returns>
    /// <exception cref="InvalidOperationException">Thrown when Git cannot start or clone the corpus.</exception>
    public static string Download() => Download(Repository, reference: null, plugin: false);

    /// <summary>Resolves the corpus, downloading through the given function when no local checkout was supplied.</summary>
    /// <param name="given">A local checkout, if any. It is never deleted.</param>
    /// <param name="download">Downloads the corpus and returns its path. The returned folder is deleted on dispose.</param>
    /// <returns>The corpus.</returns>
    internal static AiCorpus Resolve(string? given, Func<string> download) =>
        given is null ? new AiCorpus(download(), true) : new AiCorpus(given, false);

    /// <summary>Clones the repository into a new folder under the given root; a failed clone leaves no folder behind.</summary>
    /// <param name="repository">The Git repository to clone.</param>
    /// <param name="root">The folder to create the checkout folder in.</param>
    /// <returns>The checkout path.</returns>
    internal static string Download(string repository, string root)
    {
        Directory.CreateDirectory(root);
        return Clone(repository, Path.Combine(root, Guid.NewGuid().ToString("N")), reference: null, plugin: false);
    }

    internal static string Download(string repository, string? reference, bool plugin)
    {
        var checkout = Directory.CreateTempSubdirectory(plugin ? "cratis-ai-plugin-" : "cratis-ai-corpus-");
        return Clone(repository, checkout.FullName, reference, plugin);
    }

    /// <summary>
    /// Describes a Git process that works only on the repository named by its arguments: variables that would point
    /// it at the caller's repository are removed and Git never prompts.
    /// </summary>
    /// <param name="arguments">The Git arguments.</param>
    /// <returns>The start information, with standard output and error redirected.</returns>
    internal static ProcessStartInfo Git(IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            Environment = { ["GIT_TERMINAL_PROMPT"] = "0" },
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        foreach (var variable in _repositoryEnvironment) start.Environment.Remove(variable);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        return start;
    }

    static string Clone(string repository, string destination, string? reference, bool plugin)
    {
        var subject = repository == Repository ? "the Cratis AI corpus" : $"'{repository}'";
        try
        {
            if (reference is not null && AiPluginReference.IsCommitHash(reference))
            {
                FetchCommit(repository, destination, reference, plugin, subject);
                return destination;
            }

            var arguments = new List<string> { "-c", "protocol.ext.allow=never", "-c", $"core.hooksPath={NoHooks(destination)}", "clone", "--depth", "1", "--quiet" };
            if (plugin)
            {
                arguments.Add("-c");
                arguments.Add("core.symlinks=false");
            }
            if (reference is not null)
            {
                arguments.Add("--branch");
                arguments.Add(reference);
            }
            arguments.Add("--");
            arguments.Add(repository);
            arguments.Add(destination);

            var (exitCode, _, error) = RunGit(subject, arguments);
            if (exitCode != 0) throw new InvalidOperationException($"Could not download {subject}: {error}");
            return destination;
        }
        catch
        {
            AiCorpus.DeleteFolder(destination);
            throw;
        }
    }

    static void FetchCommit(string repository, string destination, string commit, bool plugin, string subject)
    {
        RunGitOrThrow(subject, ["init", "--quiet", $"--object-format={(commit.Length == 64 ? "sha256" : "sha1")}", "--", destination]);

        var (fetchExitCode, _, fetchError) = RunGit(
            subject,
            ["-C", destination, "-c", "protocol.ext.allow=never", "fetch", "--quiet", "--depth", "1", "--no-tags", "--no-recurse-submodules", "--", repository, commit]);
        if (fetchExitCode != 0)
        {
            throw new InvalidOperationException($"Could not fetch commit {commit} from {subject}. The commit may not exist, or the host may not allow fetching a commit by hash; pin a branch or tag instead. {fetchError}");
        }

        var checkout = new List<string> { "-C", destination, "-c", $"core.hooksPath={NoHooks(destination)}" };
        if (plugin)
        {
            checkout.Add("-c");
            checkout.Add("core.symlinks=false");
        }
        checkout.AddRange(["checkout", "--quiet", "--detach", "FETCH_HEAD"]);
        RunGitOrThrow(subject, checkout);

        var head = RunGitOrThrow(subject, ["-C", destination, "rev-parse", "--verify", "HEAD"]).Trim();
        if (!string.Equals(head, commit, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Could not download {subject}: commit {commit} was requested, but the checkout is at {head}. Use the full hash of a commit, not of a tag or another object.");
        }
    }

    /// <summary>
    /// Gets a hooks folder that never exists: the fetched tree cannot contain .git, so no hook from the download
    /// (or from a relative core.hooksPath resolved inside it) can run.
    /// </summary>
    /// <param name="destination">The checkout folder.</param>
    /// <returns>The absolute hooks path to configure.</returns>
    static string NoHooks(string destination) => Path.Combine(Path.GetFullPath(destination), ".git", "no-hooks");

    static string RunGitOrThrow(string subject, IReadOnlyList<string> arguments)
    {
        var (exitCode, output, error) = RunGit(subject, arguments);
        if (exitCode != 0) throw new InvalidOperationException($"Could not download {subject}: {error}");
        return output;
    }

    static (int ExitCode, string Output, string Error) RunGit(string subject, IReadOnlyList<string> arguments)
    {
        var start = Git(arguments);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start git to download {subject}.");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output.GetAwaiter().GetResult(), error);
    }
}
