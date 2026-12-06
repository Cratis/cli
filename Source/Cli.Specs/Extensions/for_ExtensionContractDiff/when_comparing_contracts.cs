// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Extensions.for_ExtensionContractDiff;

public class when_comparing_contracts
{
    const string Component = "\n  component Card\n" +
        "    kind react\n" +
        "    platform web\n" +
        "    placeholder \"placeholders/card.html\"\n" +
        "    raises Picked\n" +
        "      key String\n" +
        "      amount Int32";

    static ExtensionContract Parse(string text)
    {
        var parsed = ExtensionContractParser.Parse(text);
        parsed.Diagnostics.ShouldBeEmpty();
        return parsed.Value!;
    }

    [Theory]
    [InlineData("orderId String", "orderId Guid")]
    [InlineData("key String", "key Guid")]
    [InlineData("key String", "key String[]")]
    [InlineData("key String", "key String optional")]
    public void should_report_a_changed_typed_shape(string before, string after)
    {
        var text = ExtensionContracts.Stripe2 + "\n" + Component;
        ExtensionContractDiff.Removed(Parse(text), Parse(text.Replace(before, after))).Length.ShouldEqual(1);
    }

    [Fact]
    public void should_ignore_moved_members_and_reordered_fields()
    {
        var text = ExtensionContracts.Stripe2 + "\n" + Component;
        var reordered = "\n\n" + text.Replace("    amount Money\n    orderId String", "    orderId String\n    amount Money")
            .Replace("      key String\n      amount Int32", "      amount Int32\n      key String");
        ExtensionContractDiff.Removed(Parse(text), Parse(reordered)).ShouldBeEmpty();
        ExtensionContractDiff.Added(Parse(text), Parse(reordered)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void should_distinguish_new_members_from_missing_members(bool drops_trigger, int removed)
    {
        var previous = Parse(ExtensionContracts.Stripe2);
        var next = Parse(drops_trigger ? ExtensionContracts.Stripe3WithoutTrigger : ExtensionContracts.Stripe3WithRefund);
        ExtensionContractDiff.Removed(previous, next).Length.ShouldEqual(removed);
        ExtensionContractDiff.Added(previous, next).Length.ShouldEqual(1);
    }
}
