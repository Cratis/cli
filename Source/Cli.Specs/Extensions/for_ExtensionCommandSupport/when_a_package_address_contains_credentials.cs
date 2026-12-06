// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Cli.Commands.Extension;

namespace Cratis.Cli.Extensions.for_ExtensionCommandSupport;

[Collection(CliSpecsCollection.Name)]
public class when_a_package_address_contains_credentials
{
    const string Sentinel = "fixture-sentinel";

    [Theory]
    [InlineData("restore", OutputFormats.Plain, false)]
    [InlineData("restore", OutputFormats.JsonCompact, true)]
    [InlineData("update", OutputFormats.Plain, true)]
    [InlineData("update", OutputFormats.JsonCompact, false)]
    [InlineData("vendor", OutputFormats.Plain, false)]
    [InlineData("vendor", OutputFormats.JsonCompact, true)]
    [InlineData("verify", OutputFormats.Plain, true)]
    [InlineData("verify", OutputFormats.JsonCompact, false)]
    public async Task should_refuse_the_address_without_printing_or_persisting_it(string command, string format, bool useSource)
    {
        var address = $"oci://fixture-user:{Sentinel}@registry.invalid/packages";
        using var project = new ExtensionProject(useSource ? "cratis/stripe" : address);
        var source = useSource ? address : null;
        var copies = Path.Combine(project.Root, "copies");
        var output = Console.Out;
        var error = Console.Error;
        await using var capturedOutput = new StringWriter();
        await using var capturedError = new StringWriter();
        Console.SetOut(capturedOutput);
        Console.SetError(capturedError);
        int code;
        try
        {
            code = command switch
            {
                "restore" => await new RestoreExtensionCommand().ExecuteAsync(null!, new() { Root = project.Model, Source = source, Output = format }, CancellationToken.None),
                "update" => await new UpdateExtensionCommand().ExecuteAsync(null!, new() { Root = project.Model, Source = source, Output = format }, CancellationToken.None),
                "vendor" => await new VendorExtensionCommand().ExecuteAsync(null!, new() { Root = project.Model, Source = source, Destination = copies, Output = format }, CancellationToken.None),
                _ => await new VerifyExtensionCommand().ExecuteAsync(null!, new() { Root = project.Model, Source = source, Target = address, Output = format }, CancellationToken.None)
            };
        }
        finally
        {
            Console.SetOut(output);
            Console.SetError(error);
        }

        code.ShouldEqual(ExitCodes.ValidationError);
        capturedOutput.ToString().ShouldNotContain(Sentinel);
        capturedError.ToString().ShouldNotContain(Sentinel);
        File.Exists(project.LockPath).ShouldBeFalse();
        Directory.Exists(copies).ShouldBeFalse();
    }
}
