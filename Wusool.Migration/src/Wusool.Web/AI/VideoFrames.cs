using System.Diagnostics;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;

namespace Wusool.Web.AI;

/// <summary>
/// Decodes bounded MP4 media from the authorized private SQL-backed file store.
/// No private video bytes are written to local disk or exposed through HTTP.
/// </summary>
public sealed class VideoFrames(IConfiguration config, IProfileFileStore files)
{
    private const int MaximumInputBytes = 8 * 1024 * 1024;
    private const int MaximumOutputBytes = 8 * 1024 * 1024;
    private const int MaximumErrorBytes = 16 * 1024;

    public async Task<IReadOnlyList<byte[]>> Extract(string key, CancellationToken ct)
    {
        var executable = config["Vision:FFmpegPath"];
        if (string.IsNullOrWhiteSpace(executable) ||
            !Path.IsPathFullyQualified(executable) ||
            !File.Exists(executable) ||
            !Guid.TryParseExact(key, "N", out _))
        {
            throw new ResourceFailure(503, "VIDEO_DECODER_UNCONFIGURED",
                "A verified local FFmpeg executable and valid private media key are required.");
        }

        // IProfileFileStore checks SQL-stored content integrity before returning bytes.
        var input = await files.ReadAsync(key, ct);
        if (input.Length is < 16 or > MaximumInputBytes ||
            System.Text.Encoding.ASCII.GetString(input, 4, 4) != "ftyp")
        {
            throw new ResourceFailure(415, "INVALID_VIDEO",
                "A bounded MP4 container is required.");
        }

        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        // Explicit pipe:0 input avoids the old disk-only <key>.cv dependency.
        // Disable network protocols and limit decoder resources/output size.
        foreach (var arg in new[]
        {
            "-nostdin", "-v", "error", "-protocol_whitelist", "pipe",
            "-enable_drefs", "0", "-max_alloc", "67108864",
            "-f", "mp4", "-i", "pipe:0",
            "-an", "-vf", "fps=1/5,scale=768:768:force_original_aspect_ratio=decrease",
            "-frames:v", "6", "-threads", "1", "-f", "image2pipe",
            "-vcodec", "mjpeg", "pipe:1"
        })
        {
            start.ArgumentList.Add(arg);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(45));

        using var process = Process.Start(start) ??
            throw new ResourceFailure(503, "VIDEO_DECODER_UNAVAILABLE",
                "Video decoder could not start.");

        try
        {
            // All three pipes must be serviced concurrently; otherwise FFmpeg can deadlock.
            var writing = FeedAsync(process.StandardInput.BaseStream, input, timeout.Token);
            var reading = Drain(process.StandardOutput.BaseStream, MaximumOutputBytes, timeout.Token);
            var errors = Drain(process.StandardError.BaseStream, MaximumErrorBytes, timeout.Token);

            await Task.WhenAll(writing, reading, errors, process.WaitForExitAsync(timeout.Token));

            if (process.ExitCode != 0)
            {
                throw new ResourceFailure(415, "VIDEO_DECODE_FAILED",
                    "The supplied video could not be safely decoded.");
            }

            var output = await reading;
            var frames = new List<byte[]>();
            var begin = -1;

            for (var i = 0; i + 1 < output.Length; i++)
            {
                if (output[i] == 0xFF && output[i + 1] == 0xD8 && begin < 0)
                    begin = i;

                if (output[i] == 0xFF && output[i + 1] == 0xD9 && begin >= 0)
                {
                    frames.Add(output[begin..(i + 2)]);
                    begin = -1;
                }
            }

            if (frames.Count is < 1 or > 6)
            {
                throw new ResourceFailure(415, "VIDEO_DECODE_FAILED",
                    "No bounded video frames were decoded.");
            }

            return frames;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ResourceFailure(504, "VIDEO_TIMEOUT", "Video decode timed out.");
        }
        finally
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
    }

    private static async Task FeedAsync(Stream stdin, byte[] data, CancellationToken ct)
    {
        try
        {
            await stdin.WriteAsync(data, ct);
            await stdin.FlushAsync(ct);
        }
        catch (IOException)
        {
            // FFmpeg may exit early on invalid video; its exit code decides the result.
        }
        finally
        {
            await stdin.DisposeAsync();
        }
    }

    private static async Task<byte[]> Drain(Stream stream, int maximum, CancellationToken ct)
    {
        using var output = new MemoryStream();
        var buffer = new byte[8192];
        int count;

        while ((count = await stream.ReadAsync(buffer, ct)) > 0)
        {
            if (output.Length + count > maximum)
            {
                throw new ResourceFailure(413, "VIDEO_OUTPUT_LIMIT",
                    "Decoded video output exceeded the safe limit.");
            }
            output.Write(buffer, 0, count);
        }

        return output.ToArray();
    }
}
