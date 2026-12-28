// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Cli.for_NewCommand.when_creating_from_a_local_template;

[Collection(CliSpecsCollection.Name)]
public class with_a_template_parameter_before_the_separator : given.a_local_template
{
    int _exitCode;
    JsonElement _result;

    async Task Because()
    {
        _exitCode = await New("sample", "--language", "csharp", "-n", "Demo", "-o", _output, "--dry-run", "--format", "json", "--Greeting", "Hi");
        _result = JsonElement.Parse(_console.ToString());
    }

    [Fact] void should_succeed() => _exitCode.ShouldEqual(ExitCodes.Success);
    [Fact] void should_apply_the_parameter() => _result.GetProperty("files")[0].GetString().ShouldEqual("Demo-Hi.txt");
}
