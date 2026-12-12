using System.Diagnostics;
using System.Net.Sockets;

namespace Wusool.Web.Configuration;

/// <summary>Starts the configured local OmniVoice service with the Wusool web app.</summary>
public sealed class OmniVoiceAutoStart(
    IConfiguration config,
    IHostEnvironment env,
    ILogger<OmniVoiceAutoStart> log) : BackgroundService
{
    private Process? process;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Yield();
        if (!OperatingSystem.IsWindows() || !config.GetValue("OmniVoice:AutoStart", true)) return;

        var endpointText = config["OmniVoice:Endpoint"] ?? OmniVoiceProxyHosting.DefaultEndpoint;
        if (!Uri.TryCreate(endpointText, UriKind.Absolute, out var endpoint)
            || !endpoint.IsLoopback || endpoint.Scheme != Uri.UriSchemeHttp) return;

        var folder = Path.GetFullPath(config["OmniVoice:Directory"]
            ?? Path.Combine(env.ContentRootPath, "..", "..", "tools", "wusool-voice"));
        var launcher = Path.Combine(folder, "Start-Voice.bat");
        if (!File.Exists(launcher))
        {
            log.LogWarning("OmniVoice was not started: Start-Voice.bat was not found in {Folder}.", folder);
            return;
        }

        try
        {
            while (!ct.IsCancellationRequested)
            {
                if (!await Listening(endpoint, ct))
                {
                    try { await RunVoice(launcher, folder, endpoint, ct); }
                    catch (System.ComponentModel.Win32Exception ex)
                    {
                        log.LogWarning(ex, "Could not start OmniVoice. Retrying in five seconds.");
                    }
                    finally { Stop(); }
                }
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }

    private async Task RunVoice(string launcher, string folder, Uri endpoint, CancellationToken ct)
    {
        var info = new ProcessStartInfo("cmd.exe")
        {
            WorkingDirectory = folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        // Full path: a bare batch name is not found in the working directory when NoDefaultCurrentDirectoryInExePath is set.
        info.Arguments = "/c \"\"" + launcher + "\"\"";
        info.Environment["WUSOOL_OMNIVOICE_PORT"] = endpoint.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        info.Environment["PYTHONUNBUFFERED"] = "1";
        info.Environment["PYTHONIOENCODING"] = "utf-8";
        process = Process.Start(info);
        if (process is null)
        {
            log.LogWarning("OmniVoice could not be started. Run Start-Voice.bat in {Folder} to inspect setup.", folder);
            return;
        }
        process.OutputDataReceived += (_, line) => { if (line.Data is not null) log.LogInformation("OmniVoice: {Line}", line.Data); };
        process.ErrorDataReceived += (_, line) => { if (line.Data is not null) log.LogWarning("OmniVoice: {Line}", line.Data); };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        log.LogInformation("Started local OmniVoice process on {Endpoint}.", endpoint);
        await process.WaitForExitAsync(ct);
        log.LogWarning("OmniVoice stopped (exit code {Code}). Retrying in five seconds.", process.ExitCode);
    }

    private static async Task<bool> Listening(Uri endpoint, CancellationToken ct)
    {
        using var client = new TcpClient();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(1));
        try
        {
            await client.ConnectAsync(endpoint.Host.Trim('[', ']'), endpoint.Port, limit.Token);
            return true;
        }
        catch (SocketException) { return false; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return false; }
    }

    private void Stop()
    {
        if (process is null) return;
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { }
        process.Dispose();
        process = null;
    }

}
