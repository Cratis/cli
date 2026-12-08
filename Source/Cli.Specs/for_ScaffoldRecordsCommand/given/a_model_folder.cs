// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.Specs;

namespace Cratis.Cli.for_ScaffoldRecordsCommand.given;

public class a_model_folder : for_ValidateScreenplayCommand.given.a_completeness_cli_process
{
    protected string _root;

    void Establish() => _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).FullName;

    void Destroy() => Directory.Delete(_root, true);

    protected string ModelFile => Path.Combine(_root, "application.play");

    protected Task Scaffold(params string[] args) => RunCommand(["screenplay", "scaffold", "records", .. args, "--folder", _root, "-o", "plain"]);

    /// <summary>
    /// Validates the model file with executable binding and Cratis target admission, and runs its specifications.
    /// </summary>
    /// <returns>Whether it is clean, admitted and every discovered specification passed, with the specification count.</returns>
    protected async Task<(bool Clean, int Specifications)> Verify()
    {
        await RunCommand("screenplay", "validate", ModelFile, "-o", "json-compact", "--executable", "--target", "cratis", "--name", "App", "--warnaserror");
        var summary = JsonElement.Parse(_output);
        var clean = _exitCode == 0 && summary.GetProperty("valid").GetBoolean() && string.Equals(summary.GetProperty("targetAdmission").GetProperty("status").GetString(), "passed", StringComparison.Ordinal);
        var run = SpecificationRun.Of(_root, null, CancellationToken.None).Report;
        return (clean && run.Failed == 0 && run.Unsupported == 0 && run.Passed == run.Discovered, run.Discovered);
    }
}
