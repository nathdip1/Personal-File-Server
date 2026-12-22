using System.IO;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PersonalFileServer.Desktop.Features.Server;

public sealed class LanServerService : IDisposable
{
    private const int ServerPort = 5049;
    private Process? _serverProcess;

    public bool IsRunning => _serverProcess is { HasExited: false };

    public string? LocalUrl
    {
        get
        {
            var address = GetLocalIPv4Address();
            return address is null ? null : $"http://{address}:{ServerPort}";
        }
    }

    public void Start(string? remotePassword = null)
    {
        if (IsRunning) return;
        string projectPath = FindWebProjectPath();
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(projectPath)!
        };
        startInfo.ArgumentList.Add("run");
        startInfo.ArgumentList.Add("--project");
        startInfo.ArgumentList.Add(projectPath);
        startInfo.ArgumentList.Add("--no-launch-profile");
        if (!string.IsNullOrWhiteSpace(remotePassword))
            startInfo.Environment["PFS_REMOTE_PASSWORD"] = remotePassword;
        _serverProcess = Process.Start(startInfo)
            ?? throw new InvalidOperationException("The web server process could not be started.");
    }

    public void Stop()
    {
        if (_serverProcess is null) return;
        try
        {
            if (!_serverProcess.HasExited)
                _serverProcess.Kill(entireProcessTree: true);
            _serverProcess.WaitForExit(3000);
        }
        catch (InvalidOperationException) { }
        finally
        {
            _serverProcess.Dispose();
            _serverProcess = null;
        }
    }

    private static string FindWebProjectPath()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string[] candidates =
            [
                Path.Combine(directory.FullName, "PersonalFileServer.Web", "PersonalFileServer.Web.csproj"),
                Path.Combine(directory.FullName, "src", "PersonalFileServer.Web", "PersonalFileServer.Web.csproj")
            ];
            string? match = candidates.FirstOrDefault(File.Exists);
            if (match is not null) return match;
            directory = directory.Parent;
        }
        throw new FileNotFoundException("Could not locate PersonalFileServer.Web.csproj. Keep the Desktop and Web project folders in their existing solution structure.");
    }

    private static string? GetLocalIPv4Address()
    {
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up || network.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                continue;
            foreach (var address in network.GetIPProperties().UnicastAddresses)
                if (address.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address.Address))
                    return address.Address.ToString();
        }
        return null;
    }

    public void Dispose() => Stop();
}
