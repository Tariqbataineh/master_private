using System.Diagnostics;
using System.Net.Sockets;
using Wusool.Application.Catalog;
using Wusool.Web.AI;

namespace Wusool.Web.Configuration;

/// <summary>Keeps the local conversation and speech recognition process running with Wusool.</summary>
public sealed class AssistantAutoStart(
    IConfiguration config,
    IHostEnvironment environment,
    ILogger<AssistantAutoStart> log) : BackgroundService
{
    public const int DefaultPort = 8794;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!OperatingSystem.IsWindows() || !config.GetValue("WusoolAssistant:Enabled", true)
            || !config.GetValue("WusoolAssistant:AutoStart", true)) return;

        Uri endpoint;
        try { endpoint = PythonVision.LocalEndpoint(config["WusoolAssistant:Endpoint"], DefaultPort); }
        catch (ResourceFailure ex)
        {
            log.LogWarning("Assistant auto-start skipped: {Message}", ex.Message);
            return;
        }
        var directory = Path.GetFullPath(config["WusoolAssistant:Directory"]
            ?? Path.Combine(environment.ContentRootPath, "..", "..", "tools", "wusool-assistant"));
        var launcher = Path.Combine(directory, "Start-Assistant.bat");
        if (!File.Exists(launcher))
        {
            log.LogWarning("Assistant launcher was not found in {Directory}.", directory);
            return;
        }

        try
        {
            while (!ct.IsCancellationRequested)
            {
                if (!await IsListening(endpoint, ct))
                    await RunAssistant(launcher, directory, endpoint, ct);
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }

    private async Task RunAssistant(string launcher, string directory, Uri endpoint, CancellationToken ct)
    {
        var info = new ProcessStartInfo("cmd.exe")
        {
            Arguments = "/d /c \"\"" + launcher + "\"\"",
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        info.Environment["WUSOOL_ASSISTANT_PORT"] = endpoint.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (Uri.TryCreate(config["OmniVoice:Endpoint"] ?? OmniVoiceProxyHosting.DefaultEndpoint, UriKind.Absolute, out var voice)
            && voice.IsLoopback && voice.Scheme == Uri.UriSchemeHttp)
            info.Environment["WUSOOL_OMNIVOICE_PORT"] = voice.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        info.Environment["PYTHONIOENCODING"] = "utf-8";

        try
        {
            using var process = Process.Start(info);
            if (process is null) return;
            try
            {
                process.OutputDataReceived += (_, line) => { if (line.Data is not null) log.LogInformation("Assistant: {Line}", line.Data); };
                process.ErrorDataReceived += (_, line) => { if (line.Data is not null) log.LogWarning("Assistant: {Line}", line.Data); };
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                log.LogInformation("Started local assistant on {Endpoint}.", endpoint);
                await process.WaitForExitAsync(ct);
                log.LogWarning("Local assistant exited with code {ExitCode}. Retrying in five seconds.", process.ExitCode);
            }
            finally
            {
                try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) { }
            }
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            log.LogWarning(ex, "Could not start or stop the local assistant process.");
        }
    }

    private static async Task<bool> IsListening(Uri endpoint, CancellationToken ct)
    {
        using var client = new TcpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(1));
        try
        {
            await client.ConnectAsync(endpoint.Host.Trim('[', ']'), endpoint.Port, timeout.Token);
            return true;
        }
        catch (SocketException) { return false; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return false; }
    }
}
