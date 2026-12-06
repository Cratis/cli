// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Cli.Commands.Extension;
using Cratis.Screenplay.Extensions;

namespace Cratis.Cli.Extensions.for_UpdateExtensionCommand;

[Collection(CliSpecsCollection.Name)]
public class when_reviewing_an_update
{
    [Theory]
    [InlineData(OutputFormats.Plain, false, false, false)]
    [InlineData(OutputFormats.Json, false, false, false)]
    [InlineData(OutputFormats.JsonCompact, false, false, false)]
    [InlineData(OutputFormats.Json, true, false, false)]
    [InlineData(OutputFormats.JsonCompact, false, true, false)]
    [InlineData(OutputFormats.Plain, false, false, true)]
    public async Task should_flush_the_preview_before_mutation(string format, bool quiet, bool stale, bool renderFails)
    {
        using var project = new ExtensionProject();
        project.AllowPublisher();
        var pinned = ExtensionPackageFactory.Signed("2.3.1", ExtensionContracts.Stripe2);
        var candidate = ExtensionPackageFactory.Signed("2.4.0", ExtensionContracts.Stripe3WithRefund);
        project.Lock("2", pinned);
        var source = new VendoredExtensionStore(Path.Combine(project.Root, "source"));
        await source.Push(pinned, CancellationToken.None);
        await source.Push(candidate, CancellationToken.None);
        var before = await File.ReadAllBytesAsync(project.LockPath, CancellationToken.None);
        byte[]? observed = null;
        string? preview = null;
        string? stdoutAtPreview = null;
        var plain = format == OutputFormats.Plain;
        var stdout = Console.Out;
        var stderr = Console.Error;
        var cache = Environment.GetEnvironmentVariable(ExtensionCache.EnvironmentVariable);
        await using var output = new PreviewWriter();
        await using var error = new PreviewWriter();
        var previewStream = plain ? output : error;
        previewStream.OnFlush = () =>
        {
            observed = File.ReadAllBytes(project.LockPath);
            preview = previewStream.ToString();
            stdoutAtPreview = output.ToString();
            project.Cache.TryRead(candidate.Digest).ShouldBeNull();
            if (stale) File.AppendAllText(project.LockPath, "\n");
            if (renderFails) throw new InvalidOperationException();
        };

        int? exitCode = null;
        Exception? failure;
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            Environment.SetEnvironmentVariable(ExtensionCache.EnvironmentVariable, project.Cache.Root);
            var command = new UpdateExtensionCommand();
            var settings = new UpdateExtensionSettings
            {
                Root = project.Model,
                Source = source.Description,
                Output = format,
                Quiet = quiet
            };
            failure = await Catch.Exception(async () => exitCode = await command.ExecuteAsync(null!, settings, CancellationToken.None));
        }
        finally
        {
            Console.SetOut(stdout);
            Console.SetError(stderr);
            Environment.SetEnvironmentVariable(ExtensionCache.EnvironmentVariable, cache);
        }

        (observed?.SequenceEqual(before) ?? false).ShouldBeTrue();
        string.IsNullOrWhiteSpace(preview).ShouldBeFalse();
        if (stale || renderFails)
        {
            if (renderFails) failure.ShouldBeOfExactType<InvalidOperationException>();
            else exitCode.ShouldEqual(ExitCodes.ValidationError);
            var expected = stale ? [.. before, (byte)'\n'] : before;
            (await File.ReadAllBytesAsync(project.LockPath, CancellationToken.None)).SequenceEqual(expected).ShouldBeTrue();
            project.Cache.TryRead(candidate.Digest).ShouldBeNull();
            return;
        }

        failure.ShouldBeNull();
        exitCode.ShouldEqual(ExitCodes.Success);
        ExtensionLock.Parse(project.LockText).Value!.Find("cratis/stripe")!.Digest.ShouldEqual(candidate.Digest);
        if (plain)
        {
            output.ToString()[preview!.Length..].Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length.ShouldEqual(1);
            return;
        }

        stdoutAtPreview.ShouldBeEmpty();
        using var json = JsonDocument.Parse(output.ToString());
        json.RootElement.GetProperty("lockChanged").GetBoolean().ShouldBeTrue();
        var outcome = json.RootElement.GetProperty("outcomes")[0];
        outcome.GetProperty("status").GetString().ShouldEqual("updated");
        outcome.GetProperty("digest").GetString().ShouldEqual(candidate.Digest);
        json.RootElement.GetProperty("changes")[0].GetProperty("added").GetArrayLength().ShouldEqual(1);
    }

    sealed class PreviewWriter : StringWriter
    {
        internal Action? OnFlush { get; set; }

        public override void Flush()
        {
            var observe = OnFlush;
            OnFlush = null;
            observe?.Invoke();
            base.Flush();
        }
    }
}
