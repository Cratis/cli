// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Extensions;

namespace Cratis.Cli.Commands.Run.for_RunExtensions;

public class when_a_cached_publishers_key_is_no_longer_trusted : given.an_admission
{
    void Establish()
    {
        Restore();
        File.Delete(ExtensionAllowList.PathFor(Project.Root));
        new ExtensionAllowList([]).Add(Project.Root, new(Pinned.Signature!.Publisher, ExtensionPackageFactory.FingerprintOf("https://github.com/other")));
    }

    Task Because() => Admit(Project.Model, true);

    [Fact] void should_refuse_to_start() => Admitted.ExitCode.ShouldEqual(ExitCodes.ValidationError);
    [Fact] void should_report_a_signature_failure() => Output.ShouldContain($"({nameof(ExtensionFailureKind.SignatureInvalid)})");
    [Fact] void should_not_deliver_any_publisher_keys() => Admitted.Keys.ShouldBeEmpty();
}
