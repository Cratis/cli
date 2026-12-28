// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Extension;
using Cratis.Cli.Commands.Version;

namespace Cratis.Cli;

/// <summary>
/// Rejects unhandled arguments before command execution or other interception effects.
/// </summary>
/// <param name="next">The interceptor to invoke after validating the command line.</param>
internal sealed class UnknownOptionInterceptor(ICommandInterceptor next) : ICommandInterceptor
{
    /// <inheritdoc/>
    public void Intercept(CommandContext context, CommandSettings settings)
    {
        if (settings is not IHandlesRemainingArguments && FirstRemainingOption(context.Remaining) is { } option)
        {
            throw new UnknownOption(option, CommandPath(context), ResolveFormat(settings));
        }

        next.Intercept(context, settings);
    }

    /// <inheritdoc/>
    public void InterceptResult(CommandContext context, CommandSettings settings, ref int result) =>
        next.InterceptResult(context, settings, ref result);

    static string? FirstRemainingOption(IRemainingArguments remaining) =>
        remaining.Parsed.FirstOrDefault()?.Key ?? (remaining.Raw.Count > 0 ? remaining.Raw[0] : null);

    /// <summary>
    /// Gets the command path. Spectre's branch defaults do not expose WithData and have no positional arguments.
    /// </summary>
    /// <param name="context">The context of the selected command.</param>
    /// <returns>The path of the selected command.</returns>
    static string CommandPath(CommandContext context) =>
        context.Data as string ?? string.Join(' ', context.Arguments.TakeWhile(argument => !argument.StartsWith('-')));

    static string ResolveFormat(CommandSettings settings) => settings switch
    {
        GlobalSettings global => global.ResolveOutputFormat(),
        SelfUpdateSettings update => SelfUpdateCommand.ResolveFormat(update.Output),
        NewExtensionSettings extension => extension.Format,
        _ => new GlobalSettings().ResolveOutputFormat()
    };
}
