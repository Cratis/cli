// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Cli.for_RunInputContainment;

[Collection(CliSpecsCollection.Name)]
public class when_running_with_documented_mail_settings : given.an_onboarding_model
{
    string _record;

    async Task Establish()
    {
        await UseLegalDocument("terms.md");
        await File.WriteAllTextAsync(Path.Combine(_folder, "terms.md"), Terms);
        await File.AppendAllTextAsync(_project.PathFor("development"),
            "  onboarding.email.sender: welcome@example.com\n" +
            "  onboarding.email.server.host: smtp.example.com\n" +
            "  onboarding.email.server.port: '587'\n" +
            "  onboarding.email.server.username: mailer\n" +
            "  onboarding.email.server.password: example-value\n");
        _record = Path.Combine(_tools, "mail-settings");
        RecordDocker(
            "if [ \"$1\" = run ]; then\n" +
            "  for arg in \"$@\"; do\n    case \"$arg\" in\n" +
            "      *:/run/cratis/secrets:ro)\n        directory=${arg%:/run/cratis/secrets:ro}\n" +
            "        for file in \"$directory\"/onboarding.email.*; do\n" +
            "          printf '%s=' \"${file##*/}\"; /bin/cat \"$file\"; printf '\\n'\n" +
            $"        done > '{_record}' ;;\n" +
            "    esac\n  done\n  exit 1\nfi");
    }

    async Task Because() => await Run(_folder, "--tag", "1.2.0").WaitAsync(TimeSpan.FromSeconds(20));

    [Unix.Fact] void should_mount_the_five_settings_as_files_for_the_stage() =>
        File.ReadAllLines(_record).Order(StringComparer.Ordinal).ToArray().ShouldEqual([
            "onboarding.email.sender=welcome@example.com", "onboarding.email.server.host=smtp.example.com",
            "onboarding.email.server.password=example-value", "onboarding.email.server.port=587", "onboarding.email.server.username=mailer"]);
}
