using System.Diagnostics;
using System.Net.Sockets;

namespace Wusool.Web.Configuration;

/// <summary>
/// Development convenience: starts the local Python guide (tools/orange-irbid-guide/server.py) together with Wusool,
/// so nobody has to open a second terminal. If the guide is already listening it is left alone.
/// Only the process started here is stopped again. Turn off with "OrangeGuide:AutoStart": false.
/// </summary>
public sealed class OrangeGuideAutoStart(IConfiguration config, IHostEnvironment env, ILogger<OrangeGuideAutoStart> log) : BackgroundService
{
 Process? process;

 protected override async Task ExecuteAsync(CancellationToken ct)
 {
  await Task.Yield();
  if (!env.IsDevelopment() || !config.GetValue<bool>("OrangeGuide:Enabled") || !config.GetValue("OrangeGuide:AutoStart", true)) return;
  if (!Uri.TryCreate(config["OrangeGuide:Endpoint"] ?? "http://127.0.0.1:8780", UriKind.Absolute, out var endpoint)
      || !endpoint.IsLoopback || endpoint.Scheme != "http") return;

  var folder = Path.GetFullPath(config["OrangeGuide:Directory"]
   ?? Path.Combine(env.ContentRootPath, "..", "..", "tools", "orange-irbid-guide"));
  if (!File.Exists(Path.Combine(folder, "server.py")))
  {
   log.LogWarning("Orange guide was not started: server.py was not found in {Folder}.", folder);
   return;
  }

  try
  {
   if (await Listening(endpoint, ct))
   {
    log.LogInformation("Orange guide is already running at {Endpoint}.", endpoint);
    return;
   }
   var configured = config["OrangeGuide:Python"];
   string[] commands = string.IsNullOrWhiteSpace(configured) ? ["python", "py", "python3"] : [configured];
   foreach (var command in commands)
   {
    process = Launch(command, folder, endpoint.Port);
    if (process is null) continue;
    // The service loads its reference photos before it listens.
    for (var second = 0; second < 90 && !process.HasExited; second++)
    {
     await Task.Delay(1000, ct);
     if (!await Listening(endpoint, ct)) continue;
     log.LogInformation("Orange guide started with Wusool at {Endpoint}.", endpoint);
     await process.WaitForExitAsync(ct);
     log.LogWarning("Orange guide stopped (exit code {Code}). Restart Wusool to start it again.", process.ExitCode);
     return;
    }
    Stop();
   }
   log.LogWarning("Orange guide could not be started. Run start.bat in {Folder} to see the Python error.", folder);
  }
  catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
 }

 Process? Launch(string command, string folder, int port)
 {
  var info = new ProcessStartInfo(command)
  {
   WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
   RedirectStandardOutput = true, RedirectStandardError = true
  };
  info.ArgumentList.Add("server.py");
  info.ArgumentList.Add("--port");
  info.ArgumentList.Add(port.ToString(System.Globalization.CultureInfo.InvariantCulture));
  info.Environment["PYTHONUNBUFFERED"] = "1";
  info.Environment["PYTHONIOENCODING"] = "utf-8";
  try
  {
   var started = Process.Start(info);
   if (started is null) return null;
   // Both pipes must be drained, otherwise the service blocks once a pipe fills up.
   started.OutputDataReceived += (_, line) => { if (line.Data is not null) log.LogDebug("Orange guide: {Line}", line.Data); };
   started.ErrorDataReceived += (_, line) => { if (line.Data is not null) log.LogDebug("Orange guide: {Line}", line.Data); };
   started.BeginOutputReadLine();
   started.BeginErrorReadLine();
   return started;
  }
  catch (System.ComponentModel.Win32Exception) { return null; } // this command is not installed
 }

 static async Task<bool> Listening(Uri endpoint, CancellationToken ct)
 {
  using var client = new TcpClient();
  using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
  limit.CancelAfter(TimeSpan.FromSeconds(1));
  try { await client.ConnectAsync(endpoint.Host.Trim('[', ']'), endpoint.Port, limit.Token); return true; }
  catch (SocketException) { return false; }
  catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return false; }
 }

 void Stop()
 {
  if (process is null) return;
  try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
  catch (InvalidOperationException) { }
  process.Dispose();
  process = null;
 }

 public override async Task StopAsync(CancellationToken ct)
 {
  await base.StopAsync(ct);
  Stop();
 }
}
