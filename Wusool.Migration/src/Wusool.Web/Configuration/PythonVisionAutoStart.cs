using System.Diagnostics;
using System.Net.Sockets;
using Wusool.Application.Catalog;
using Wusool.Web.AI;

namespace Wusool.Web.Configuration;

/// <summary>Starts the local photo detector with Wusool. It runs on the processor: the graphics card's memory is already
/// full with the assistant and the voice, and a photo analysis can afford a few extra seconds.</summary>
public sealed class PythonVisionAutoStart(IConfiguration config, IHostEnvironment environment, ILogger<PythonVisionAutoStart> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!OperatingSystem.IsWindows() || !config.GetValue("PythonVision:Enabled", false) || !config.GetValue("PythonVision:AutoStart", false)) return;

        Uri endpoint;
        try { endpoint = PythonVision.LocalEndpoint(config["PythonVision:Endpoint"], 8781); }
        catch (ResourceFailure e) { log.LogWarning("Photo analysis was not started: {Message}", e.Message); return; }

        var folder = Path.GetFullPath(config["PythonVision:Directory"]
            ?? Path.Combine(environment.ContentRootPath, "..", "..", "..", "accessibility-detector"));
        var python = Path.Combine(folder, ".venv", "Scripts", "python.exe");
        if (!File.Exists(python) || !File.Exists(Path.Combine(folder, "vision_service.py")))
        {
            log.LogWarning("Photo analysis was not started: its Python environment was not found in {Folder}.", folder);
            return;
        }

        using (var probe = new TcpClient())
        {
            try { await probe.ConnectAsync(endpoint.Host.Trim('[', ']'), endpoint.Port, ct); return; } // already running
            catch (SocketException) { }
        }

        var info = new ProcessStartInfo(python)
        {
            WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[] { "-B", "vision_service.py", "--port", endpoint.Port.ToString(System.Globalization.CultureInfo.InvariantCulture) })
            info.ArgumentList.Add(argument);
        info.Environment["CUDA_VISIBLE_DEVICES"] = "-1";
        info.Environment["PYTHONIOENCODING"] = "utf-8";

        try
        {
            using var process = Process.Start(info);
            if (process is null) return;
            try
            {
                process.OutputDataReceived += (_, line) => { if (line.Data is not null) log.LogInformation("Vision: {Line}", line.Data); };
                process.ErrorDataReceived += (_, line) => { if (line.Data is not null) log.LogWarning("Vision: {Line}", line.Data); };
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                await process.WaitForExitAsync(ct);
                log.LogWarning("Photo analysis stopped (exit code {Code}). Restart Wusool to start it again.", process.ExitCode);
            }
            finally
            {
                try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) { }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (System.ComponentModel.Win32Exception e) { log.LogWarning(e, "Could not start the photo analysis process."); }
    }
}
