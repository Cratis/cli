// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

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

    protected void RecordDocker(string script)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.WriteAllText(Path.Combine(_tools, "docker"), $"#!/bin/sh\nprintf '%s\\n' \"$@\" >> '{_dockerArguments}'\n{script}\n");
        }
    }
}
