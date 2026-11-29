// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Extensions.Verification.Backend;
using Cratis.Screenplay.Extensions;
using Cratis.Stage.Extensions.Protocol;

namespace Cratis.Cli.Extensions.for_BackendRuntimeCheck;

public class when_comparing_the_described_contract : Specification
{
    static readonly ExtensionContract _expected = new("Demo", default!)
    {
        Abilities = [new("Ping", "idempotent", [], [], [], default!)],
        Triggers = [new("Started", [], default!)],
        Settings = [new("token", ExtensionSettingExposure.Secret, default!)]
    };

    [Theory]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("duplicate")]
    void should_reject_inexact_member_sets(string difference)
    {
        var actual = Matching();
        switch (difference)
        {
            case "missing":
                actual.Abilities.Clear();
                actual.Triggers.Clear();
                actual.Settings.Clear();
                break;
            case "extra":
                actual.Abilities.Add(new AbilityDeclaration { Name = "ping" });
                actual.Triggers.Add(new TriggerDeclaration { Name = "started" });
                actual.Settings.Add(new SettingDeclaration { Name = "Token" });
                break;
            case "duplicate":
                actual.Abilities.Add(actual.Abilities[0].Clone());
                actual.Triggers.Add(actual.Triggers[0].Clone());
                actual.Settings.Add(actual.Settings[0].Clone());
                break;
        }

        BackendExpectations.Differences(_expected, null, actual).Count().ShouldEqual(3);
    }

    [Fact]
    void should_compare_declared_effects_and_both_secret_flag_directions()
    {
        var actual = Matching();
        actual.Abilities[0].Effect = EffectClass.Safe;
        actual.Settings[0].Secret = false;
        actual.Settings.Add(new SettingDeclaration { Name = "endpoint", Secret = true });
        var expected = _expected with { Settings = _expected.Settings.Add(new("endpoint", ExtensionSettingExposure.Public, default!)) };
        BackendExpectations.Differences(expected, null, actual).Count().ShouldEqual(3);
    }

    [Fact]
    void should_not_compare_fields_that_the_contract_does_not_declare()
    {
        var actual = Matching();
        actual.Version = "anything";
        actual.HttpRoutes.Add("/callback");
        actual.Settings[0].Required = true;
        actual.Abilities[0].ContractMajor = 21;
        actual.Abilities[0].Outcomes.Add("success");
        actual.Abilities[0].Effect = EffectClass.Once;
        var expected = _expected with { Abilities = [_expected.Abilities[0] with { EffectClass = null }] };
        BackendExpectations.Differences(expected, null, actual).ShouldBeEmpty();
    }

    static DescribeResponse Matching() => new()
    {
        Name = "Demo",
        Abilities = { new AbilityDeclaration { Name = "Ping", Effect = EffectClass.Idempotent } },
        Triggers = { new TriggerDeclaration { Name = "Started" } },
        Settings = { new SettingDeclaration { Name = "token", Secret = true } }
    };
}
