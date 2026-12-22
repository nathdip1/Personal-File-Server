
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using PersonalFileServer.Desktop.Features.Server;
using PersonalFileServer.Desktop.Features.Storage;

namespace PersonalFileServer.Desktop;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<StorageFolder> _folders = [];
    private readonly StorageConfigurationService _storageService = new();
    private readonly LanServerService _serverService = new();
    private readonly RemoteTunnelService _remoteTunnelService = new();

    private CancellationTokenSource? _statusCancellation;
    private string? _discoveredRemoteUrl;

    public MainWindow()
    {
        InitializeComponent();

        FolderList.ItemsSource = _folders;

        LoadFolders();
        UpdateStatus();

        LogMessage("Application started.");
        LogMessage("Ready.");

        _remoteTunnelService.UrlDiscovered += url =>
        {
            Dispatcher.Invoke(() =>
            {
                _discoveredRemoteUrl = url;
                RemoteUrlText.Text = $"Remote access: {url}";
                CopyRemoteUrlButton.IsEnabled = true;

                LogMessage($"Remote URL generated: {url}");
            });
        };

        _remoteTunnelService.OutputReceived += line =>
        {
            Dispatcher.Invoke(() =>
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    LogMessage("[Cloudflare] " + line);

                    if (line.Contains("ERR", StringComparison.OrdinalIgnoreCase))
                    {
                        ServerStatusText.Text = "Tunnel message: " + line;
                    }
                }
            });
        };

        Closed += (_, _) =>
        {
            _statusCancellation?.Cancel();
            _remoteTunnelService.Dispose();
            _serverService.Dispose();
        };
    }

    private void LogMessage(string message)
    {
        string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        string formattedMessage = $"[{timestamp}] {message}";

        ApplicationMessagesTextBox.AppendText(formattedMessage + Environment.NewLine);
        ApplicationMessagesTextBox.ScrollToEnd();
    }

    private void LoadFolders()
    {
        foreach (var folder in _storageService.Load())
        {
            _folders.Add(folder);
        }

        LogMessage($"{_folders.Count} storage folder(s) loaded.");
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select a storage folder",
            Multiselect = false
        };

        if (dialog.ShowDialog() != true)
            return;

        string selectedPath = Path.GetFullPath(dialog.FolderName);

        if (!Directory.Exists(selectedPath))
            return;

        bool alreadyExists = _folders.Any(folder =>
            string.Equals(
                folder.Path,
                selectedPath,
                StringComparison.OrdinalIgnoreCase));

        if (alreadyExists)
        {
            MessageBox.Show(
                "This folder has already been added.",
                "Folder already exists",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            LogMessage($"Folder already exists: {selectedPath}");
            return;
        }

        string folderName = Path.GetFileName(
            selectedPath.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar));

        _folders.Add(new StorageFolder
        {
            Name = string.IsNullOrEmpty(folderName) ? selectedPath : folderName,
            Path = selectedPath
        });

        SaveFolders();
        UpdateStatus();

        LogMessage($"Folder added: {selectedPath}");
    }

    private void RemoveFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element &&
            element.DataContext is StorageFolder folder)
        {
            _folders.Remove(folder);

            SaveFolders();
            UpdateStatus();

            LogMessage($"Folder removed: {folder.Path}");
        }
    }

    private void RemoteAccessCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (RemotePasswordBox is not null)
        {
            RemotePasswordBox.IsEnabled =
                RemoteAccessCheckBox.IsChecked == true;
        }
    }

    private void StartServer_Click(object sender, RoutedEventArgs e)
    {
        bool enableRemote = RemoteAccessCheckBox.IsChecked == true;

        string? password = enableRemote
            ? RemotePasswordBox.Password
            : null;

        if (enableRemote && string.IsNullOrWhiteSpace(password))
        {
            MessageBox.Show(
                "Enter a password for remote access. LAN access does not require a password.",
                "Remote password required",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            LogMessage("Server start cancelled: remote password was not provided.");
            return;
        }

        if (enableRemote && password!.Length < 8)
        {
            MessageBox.Show(
                "Use a remote password of at least 8 characters.",
                "Password too short",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            LogMessage("Server start cancelled: remote password is too short.");
            return;
        }

        try
        {
            _discoveredRemoteUrl = null;
            CopyRemoteUrlButton.IsEnabled = false;

            _serverService.Start(password);

            StartServerButton.IsEnabled = false;
            StopServerButton.IsEnabled = true;

            RemoteAccessCheckBox.IsEnabled = false;
            RemotePasswordBox.IsEnabled = false;

            ServerStatusText.Text = "Starting LAN server...";

            ServerUrlText.Text = _serverService.LocalUrl is string url
                ? $"LAN access (no password): {url}"
                : "LAN access: no active IPv4 address detected.";

            LogMessage("Server start requested.");
            LogMessage("LAN server is starting.");

            if (enableRemote)
            {
                try
                {
                    _remoteTunnelService.Start();

                    RemoteUrlText.Text =
                        "Remote access: starting Cloudflare Quick Tunnel...";

                    LogMessage("Remote access enabled.");
                    LogMessage("Starting Cloudflare Quick Tunnel...");
                }
                catch (Exception ex)
                {
                    RemoteUrlText.Text =
                        "Remote access unavailable: " + ex.Message;

                    LogMessage("Remote tunnel failed to start: " + ex.Message);

                    MessageBox.Show(
                        "The LAN server started, but the remote tunnel could not start. " +
                        "Check that cloudflared.exe is installed in a supported location.\n\n" +
                        ex.Message,
                        "Remote tunnel unavailable",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }
            else
            {
                RemoteUrlText.Text = "Remote access: disabled";

                LogMessage("Remote access is disabled.");
            }

            _ = RefreshServerStatusAsync();
        }
        catch (Exception ex)
        {
            LogMessage("Unable to start server: " + ex.Message);

            MessageBox.Show(
                ex.Message,
                "Unable to start server",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void CopyRemoteUrl_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_discoveredRemoteUrl))
        {
            LogMessage("Copy URL requested, but no remote URL is available.");
            return;
        }

        try
        {
            Clipboard.SetText(_discoveredRemoteUrl);

            LogMessage("Remote URL copied to clipboard.");
            ServerStatusText.Text = "Remote URL copied.";
        }
        catch (Exception ex)
        {
            LogMessage("Unable to copy remote URL: " + ex.Message);

            MessageBox.Show(
                "Unable to copy the remote URL.\n\n" + ex.Message,
                "Clipboard error",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void CopyMessages_Click(object sender, RoutedEventArgs e)
    {
        string messages = ApplicationMessagesTextBox.Text;

        if (string.IsNullOrWhiteSpace(messages))
        {
            MessageBox.Show(
                "There are no application messages to copy.",
                "Nothing to copy",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            return;
        }

        try
        {
            Clipboard.SetText(messages);

            ServerStatusText.Text = "All application messages copied.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Unable to copy application messages.\n\n" + ex.Message,
                "Clipboard error",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async Task RefreshServerStatusAsync()
    {
        _statusCancellation?.Cancel();
        _statusCancellation = new CancellationTokenSource();

        CancellationToken token = _statusCancellation.Token;

        try
        {
            while (!token.IsCancellationRequested &&
                   _serverService.IsRunning)
            {
                await Task.Delay(1000, token);

                if (_remoteTunnelService.IsRunning &&
                    _remoteTunnelService.RemoteUrl is null)
                {
                    RemoteUrlText.Text =
                        "Remote access: waiting for temporary URL...";
                }
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested)
            return;

        StartServerButton.IsEnabled = true;
        StopServerButton.IsEnabled = false;

        RemoteAccessCheckBox.IsEnabled = true;
        RemotePasswordBox.IsEnabled =
            RemoteAccessCheckBox.IsChecked == true;

        ServerStatusText.Text = "Server stopped";
        ServerUrlText.Text = "LAN access: server stopped";
        RemoteUrlText.Text = "Remote access: stopped";

        CopyRemoteUrlButton.IsEnabled = false;
        _discoveredRemoteUrl = null;

        LogMessage("Server process stopped.");
    }

    private void StopServer_Click(object sender, RoutedEventArgs e)
    {
        _statusCancellation?.Cancel();

        _remoteTunnelService.Stop();
        _serverService.Stop();

        StartServerButton.IsEnabled = true;
        StopServerButton.IsEnabled = false;

        RemoteAccessCheckBox.IsEnabled = true;
        RemotePasswordBox.IsEnabled =
            RemoteAccessCheckBox.IsChecked == true;

        ServerStatusText.Text = "Server stopped";
        ServerUrlText.Text = "LAN access: server stopped";
        RemoteUrlText.Text = "Remote access: stopped";

        CopyRemoteUrlButton.IsEnabled = false;
        _discoveredRemoteUrl = null;

        LogMessage("Server stopped by user.");
    }

    private void SaveFolders()
    {
        _storageService.Save(_folders);
    }

    private void UpdateStatus()
    {
        StatusText.Text = _folders.Count == 0
            ? "No folders selected"
            : $"{_folders.Count} storage folder(s) selected";
    }
}
