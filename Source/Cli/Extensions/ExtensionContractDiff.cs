// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;
using Cratis.Screenplay.Extensions;
using Cratis.Screenplay.Syntax;

namespace Cratis.Cli.Extensions;

/// <summary>
/// Describes how one contract differs from another by what each offers: its abilities, triggers and components, and their typed shapes.
/// </summary>
/// <remarks>
/// The shape of a member is its property names and types only. Where the members sit in the contract file does not matter, so moving
/// lines in a newer contract is not a change.
/// </remarks>
public static class ExtensionContractDiff
{
    /// <summary>
    /// Lists what <paramref name="previous"/> offered that <paramref name="next"/> no longer offers, or offers with another shape.
    /// </summary>
    /// <param name="previous">The contract the model was written against.</param>
    /// <param name="next">The contract that replaces it.</param>
    /// <returns>One message per member.</returns>
    public static string[] Removed(ExtensionContract previous, ExtensionContract next) =>
        [.. ExtensionCompatibility.Mismatches(WithoutTypeLocations(previous), WithoutTypeLocations(next))];

    /// <summary>
    /// Lists what <paramref name="next"/> offers that <paramref name="previous"/> did not.
    /// </summary>
    /// <param name="previous">The contract the model was written against.</param>
    /// <param name="next">The contract that replaces it.</param>
    /// <returns>One message per member.</returns>
    public static string[] Added(ExtensionContract previous, ExtensionContract next) =>
    [
        .. next.Abilities.Where(ability => previous.Abilities.All(candidate => candidate.Name != ability.Name)).Select(ability => $"ability '{ability.Name}' is new"),
        .. next.Triggers.Where(trigger => previous.Triggers.All(candidate => candidate.Name != trigger.Name)).Select(trigger => $"trigger '{trigger.Name}' is new"),
        .. next.Components.Where(component => previous.Components.All(candidate => candidate.Name != component.Name)).Select(component => $"component '{component.Name}' is new")
    ];

    /// <summary>
    /// Normalizes type references because Screenplay 7.1 stringifies them with their source locations when comparing shapes.
    /// </summary>
    /// <param name="contract">The contract whose shape to compare.</param>
    /// <returns>The contract with location-independent type references.</returns>
    static ExtensionContract WithoutTypeLocations(ExtensionContract contract) => contract with
    {
        Abilities = [.. contract.Abilities.Select(ability => ability with { Inputs = [.. ability.Inputs.Select(WithoutTypeLocation)], Returns = [.. ability.Returns.Select(WithoutTypeLocation)] })],
        Triggers = [.. contract.Triggers.Select(trigger => trigger with { Payload = [.. trigger.Payload.Select(WithoutTypeLocation)] })],
        Components = [.. contract.Components.Select(component => component with
        {
            Properties = [.. component.Properties.Select(WithoutTypeLocation)],
            Signals = [.. component.Signals.Select(signal => signal with { Values = [.. signal.Values.Select(WithoutTypeLocation)] })]
        })]
    };

    static PropertySyntax WithoutTypeLocation(PropertySyntax property) =>
        property with { Type = new(property.Type.Name, property.Type.IsCollection, property.Type.IsOptional, SourceLocation.Start) };
}
