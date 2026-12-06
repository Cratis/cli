// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Extensions;
using Cratis.Screenplay.Syntax;
using Cratis.Stage.Extensions.Protocol;

namespace Cratis.Cli.Extensions.Verification.Backend;

internal static class BackendExpectations
{
    internal static IEnumerable<string> Differences(ExtensionContract contract, string? version, DescribeResponse response)
    {
        if (!string.Equals(contract.Name, response.Name, StringComparison.Ordinal))
        {
            yield return $"Extension name: expected '{contract.Name}', got '{response.Name}'.";
        }

        if (version is not null && !string.Equals(version, response.Version, StringComparison.Ordinal))
        {
            yield return $"Package version: expected '{version}', got '{response.Version}'.";
        }

        foreach (var difference in Compare("ability", ByName(contract.Abilities, ability => ability.Name), ByName(response.Abilities, ability => ability.Name), CompareEffect)
            .Concat(Compare("trigger", ByName(contract.Triggers, trigger => trigger.Name), ByName(response.Triggers, trigger => trigger.Name)))
            .Concat(Compare("setting", ByName(contract.Settings, setting => setting.Name), ByName(response.Settings, setting => setting.Name), CompareSecret)))
        {
            yield return difference;
        }
    }

    static string? CompareEffect(AbilitySyntax expected, AbilityDeclaration actual)
    {
        var effect = actual.Effect.ToString().ToLowerInvariant();
        return expected.EffectClass is { } declared && !string.Equals(declared, effect, StringComparison.Ordinal)
            ? $"Ability '{expected.Name}' effect: expected '{declared}', got '{effect}'."
            : null;
    }

    static string? CompareSecret(ExtensionSetting expected, SettingDeclaration actual)
    {
        var secret = expected.Exposure == ExtensionSettingExposure.Secret;
        return secret != actual.Secret ? $"Setting '{expected.Name}' secret flag: expected {secret}, got {actual.Secret}." : null;
    }

    static ILookup<string, T> ByName<T>(IEnumerable<T> declarations, Func<T, string> name) => declarations.ToLookup(name, StringComparer.Ordinal);

    static IEnumerable<string> Compare<TExpected, TActual>(
        string kind,
        ILookup<string, TExpected> contract,
        ILookup<string, TActual> backend,
        Func<TExpected, TActual, string?>? compare = null)
    {
        foreach (var name in contract.Select(entry => entry.Key).Union(backend.Select(entry => entry.Key), StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            if (!backend.Contains(name)) yield return $"Backend is missing {kind} '{name}'.";
            if (!contract.Contains(name)) yield return $"Backend declares extra {kind} '{name}'.";
            if (backend[name].Skip(1).Any()) yield return $"Backend declares duplicate {kind} '{name}'.";
            if (contract[name].Skip(1).Any()) yield return $"Contract declares duplicate {kind} '{name}'.";
            if (!contract.Contains(name) || !backend.Contains(name)) continue;
            if (compare?.Invoke(contract[name].First(), backend[name].First()) is { } mismatch)
            {
                yield return mismatch;
            }
        }
    }
}
