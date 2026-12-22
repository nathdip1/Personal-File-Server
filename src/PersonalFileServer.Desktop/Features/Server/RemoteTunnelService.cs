
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace PersonalFileServer.Desktop.Features.Server;

public sealed class RemoteTunnelService : IDisposable
{
    private Process? _process;
    private string? _remoteUrl;

    public string? RemoteUrl => _remoteUrl;
    public bool IsRunning => _process is { HasExited: false };

    public event Action<string>? UrlDiscovered;
    public event Action<string>? OutputReceived;

    public void Start()
    {
        if (IsRunning)
            return;

        string executablePath = FindCloudflared();

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        startInfo.ArgumentList.Add("tunnel");
        startInfo.ArgumentList.Add("--no-autoupdate");
        startInfo.ArgumentList.Add("--url");
        startInfo.ArgumentList.Add("http://127.0.0.1:5050");

        _process = new Process
        {
            StartInfo = startInfo,
            EnableRaisingEvents = true
        };

        _process.OutputDataReceived += HandleOutput;
        _process.ErrorDataReceived += HandleOutput;

        if (!_process.Start())
            throw new InvalidOperationException(
                "Cloudflare Tunnel could not be started.");

        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    private static string FindCloudflared()
    {
        string downloadsPath = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.UserProfile),
            "Downloads",
            "cloudflared.exe");

        string permanentPath =
            @"C:\Cloudflared\cloudflared.exe";

        string?[] candidates =
        [
            downloadsPath,
            permanentPath
        ];

        foreach (string? candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) &&
                File.Exists(candidate))
            {
                return candidate;
            }
        }

        // Finally, try Windows PATH.
        return "cloudflared";
    }

    private void HandleOutput(object sender, DataReceivedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.Data))
            return;

        OutputReceived?.Invoke(e.Data);

        Match match = Regex.Match(
            e.Data,
            @"https://[a-zA-Z0-9-]+\.trycloudflare\.com",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return;

        _remoteUrl = match.Value;
        UrlDiscovered?.Invoke(_remoteUrl);
    }

    public void Stop()
    {
        if (_process is null)
            return;

        try
        {
            if (!_process.HasExited)
                _process.Kill(entireProcessTree: true);

            _process.WaitForExit(3000);
        }
        catch (InvalidOperationException)
        {
        }
        finally
        {
            _process.Dispose();
            _process = null;
            _remoteUrl = null;
        }
    }

    public void Dispose() => Stop();
}
