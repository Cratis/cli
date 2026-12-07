// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Cratis.Cli.for_RunCommand.given;

/// <summary>
/// A healthy model, a fake Docker that starts and stops a container, and an HTTP host standing in for the Stage's status, admission and route endpoints.
/// </summary>
public class a_verifying_stage : a_run_command
{
    protected static readonly string Model = string.Join(
        '\n',
        "concept ProjectCode : String",
        "  validate",
        "    min 2",
        "module Projects",
        "  feature Registration",
        "    slice StateChange Register",
        "      command RegisterProject",
        "        code ProjectCode identifier",
        "        produces ProjectRegistered",
        "          for code",
        "          code = code",
        "      event ProjectRegistered",
        "        code ProjectCode",
        "      specification RegisteringAProject",
        "        when RegisterProject",
        "          code = \"abc\"",
        "        then ProjectRegistered",
        "          code = \"abc\"",
        "      specification RejectingAShortCode",
        "        when RegisterProject",
        "          code = \"a\"",
        "        then error",
        "    slice StateView Lookup",
        "      readmodel ProjectSummary",
        "        code ProjectCode",
        "      query ProjectByCode => ProjectSummary optional",
        "        by code ProjectCode",
        "      projection ProjectSummaryProjection => ProjectSummary",
        "        from ProjectRegistered key code",
        "          code = code",
        "      specification ShowingARegisteredProject",
        "        given ProjectRegistered",
        "          for \"abc\"",
        "          code = \"abc\"",
        "        when query ProjectByCode",
        "          code = \"abc\"",
        "        then result",
        "          code = \"abc\"");

    protected int _port;
    protected string _statusBody = "{\"state\":\"ready\",\"engine\":\"semantic\"}";
    protected string _admissionBody = "{\"engine\":\"semantic\",\"entries\":[]}";
    protected int _admissionCode = 200;
    protected int _commandCode = 200;
    protected Dictionary<string, string> Received { get; } = [];
    protected int _result;
    protected string _output;

    HttpListener _listener;
    CancellationTokenSource _shutdown;
    Task _serving;

    /// <summary>
    /// Gets the report the verification wrote.
    /// </summary>
    protected JsonElement Report => JsonElement.Parse(_output);

    /// <summary>
    /// Gets the names of the report's steps and what became of them.
    /// </summary>
    protected IReadOnlyDictionary<string, string> Steps => Report.GetProperty("steps").EnumerateArray()
        .ToDictionary(step => step.GetProperty("name").GetString()!, step => step.GetProperty("status").GetString()!);

    async Task Establish()
    {
        if (OperatingSystem.IsWindows()) return;
        await File.WriteAllTextAsync(Path.Combine(_folder, "application.play"), Model + "\n");

        var pipe = Path.Combine(_tools, "stop-pipe");
        using var createPipe = System.Diagnostics.Process.Start("/usr/bin/mkfifo", pipe);
        await createPipe.WaitForExitAsync();
        await File.WriteAllTextAsync(
            Path.Combine(_tools, "docker"),
            $"#!/bin/sh\nprintf '%s\\n' \"$@\" >> '{_dockerArguments}'\n" +
            $"case \"$1\" in\nrun) printf '%s\\n' 'cratis-container-id' ;;\nlogs) printf '%s\\n' 'Application started'; read stopped < '{pipe}' ;;\n" +
            $"stop) printf '%s\\n' stopped > '{pipe}' ;;\nps) exit 0 ;;\nesac\n");

        using var reserve = new TcpListener(IPAddress.Loopback, 0);
        reserve.Start();
        _port = ((IPEndPoint)reserve.LocalEndpoint).Port;
        reserve.Stop();
        _listener = new HttpListener();
        _listener.Prefixes.Add($"http://localhost:{_port}/");
        _listener.Start();
        _shutdown = new CancellationTokenSource();
        _serving = Serve(_shutdown.Token);
    }

    /// <summary>
    /// Verifies the model with the given settings and captures what the command wrote.
    /// </summary>
    /// <param name="settings">The settings to verify with.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    protected async Task Verify(RunSettings settings)
    {
        if (OperatingSystem.IsWindows()) return;
        settings.Path = _folder;
        settings.Port = _port;
        settings.Verify = true;
        settings.Output = OutputFormats.JsonCompact;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await using var output = new StringWriter();
        var previous = Console.Out;
        try
        {
            Console.SetOut(output);
            _result = await new RunCommand().ExecuteAsync(null!, settings, deadline.Token);
            _output = output.ToString();
        }
        finally
        {
            Console.SetOut(previous);
        }
    }

    async Task Serve(CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                var context = await _listener.GetContextAsync().WaitAsync(cancellationToken);
                Received[context.Request.Url.AbsolutePath] = context.Request.Url.Query.Length > 0 ? context.Request.Url.Query : await new StreamReader(context.Request.InputStream).ReadToEndAsync(cancellationToken);
                var (code, body) = context.Request.Url.AbsolutePath switch
                {
                    "/stage/status" => (200, _statusBody),
                    "/stage/semantic/admission" => (_admissionCode, _admissionBody),
                    "/stage/routes" => (200, "{\"commands\":{\"RegisterProject\":\"/api/c\"},\"queries\":{\"ProjectByCode\":\"/api/q\"}}"),
                    "/api/c" => (_commandCode, "{\"isSuccess\":" + (_commandCode == 200 ? "true" : "false") + ",\"validationResults\":[{\"message\":\"refused\"}]}"),
                    "/api/q" => (200, "{\"isSuccess\":true}"),
                    _ => (404, "not found")
                };
                context.Response.StatusCode = code;
                await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body), cancellationToken);
                context.Response.Close();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The spec has finished; stop accepting HTTP probes.
        }
    }

    async Task Destroy()
    {
        if (OperatingSystem.IsWindows()) return;
        await _shutdown.CancelAsync();
        await _serving;
        _listener.Close();
        _shutdown.Dispose();
    }
}
