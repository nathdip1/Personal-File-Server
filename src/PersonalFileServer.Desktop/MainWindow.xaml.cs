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

    public MainWindow()
    {
        InitializeComponent();
        FolderList.ItemsSource = _folders;
        LoadFolders();
        UpdateStatus();

        _remoteTunnelService.UrlDiscovered += url => Dispatcher.Invoke(() =>
        {
            RemoteUrlText.Text = $"Remote access: {url}";
        });
        _remoteTunnelService.OutputReceived += line => Dispatcher.Invoke(() =>
        {
            if (line.Contains("ERR", StringComparison.OrdinalIgnoreCase))
                ServerStatusText.Text = "Tunnel message: " + line;
        });

        Closed += (_, _) =>
        {
            _statusCancellation?.Cancel();
            _remoteTunnelService.Dispose();
            _serverService.Dispose();
        };
    }

    private void LoadFolders()
    {
        foreach (var folder in _storageService.Load()) _folders.Add(folder);
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Select a storage folder", Multiselect = false };
        if (dialog.ShowDialog() != true) return;
        string selectedPath = Path.GetFullPath(dialog.FolderName);
        if (!Directory.Exists(selectedPath)) return;
        bool alreadyExists = _folders.Any(folder => string.Equals(folder.Path, selectedPath, StringComparison.OrdinalIgnoreCase));
        if (alreadyExists)
        {
            MessageBox.Show("This folder has already been added.", "Folder already exists", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        string folderName = Path.GetFileName(selectedPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        _folders.Add(new StorageFolder { Name = string.IsNullOrEmpty(folderName) ? selectedPath : folderName, Path = selectedPath });
        SaveFolders();
        UpdateStatus();
    }

    private void RemoveFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is StorageFolder folder)
        {
            _folders.Remove(folder);
            SaveFolders();
            UpdateStatus();
        }
    }

    private void RemoteAccessCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (RemotePasswordBox is not null)
            RemotePasswordBox.IsEnabled = RemoteAccessCheckBox.IsChecked == true;
    }

    private void StartServer_Click(object sender, RoutedEventArgs e)
    {
        bool enableRemote = RemoteAccessCheckBox.IsChecked == true;
        string? password = enableRemote ? RemotePasswordBox.Password : null;

        if (enableRemote && string.IsNullOrWhiteSpace(password))
        {
            MessageBox.Show("Enter a password for remote access. LAN access does not require a password.",
                "Remote password required", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (enableRemote && password!.Length < 8)
        {
            MessageBox.Show("Use a remote password of at least 8 characters.",
                "Password too short", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            _serverService.Start(password);
            StartServerButton.IsEnabled = false;
            StopServerButton.IsEnabled = true;
            RemoteAccessCheckBox.IsEnabled = false;
            RemotePasswordBox.IsEnabled = false;
            ServerStatusText.Text = "Starting LAN server...";
            ServerUrlText.Text = _serverService.LocalUrl is string url
                ? $"LAN access (no password): {url}"
                : "LAN access: no active IPv4 address detected.";

            if (enableRemote)
            {
                try
                {
                    _remoteTunnelService.Start();
                    RemoteUrlText.Text = "Remote access: starting Cloudflare Quick Tunnel...";
                }
                catch (Exception ex)
                {
                    RemoteUrlText.Text = "Remote access unavailable: " + ex.Message;
                    MessageBox.Show(
                        "The LAN server started, but the remote tunnel could not start. " +
                        "Install cloudflared on the host PC and ensure it is available on PATH.\n\n" + ex.Message,
                        "Remote tunnel unavailable", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            else
            {
                RemoteUrlText.Text = "Remote access: disabled";
            }

            _ = RefreshServerStatusAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Unable to start server", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task RefreshServerStatusAsync()
    {
        _statusCancellation?.Cancel();
        _statusCancellation = new CancellationTokenSource();
        CancellationToken token = _statusCancellation.Token;

        try
        {
            while (!token.IsCancellationRequested && _serverService.IsRunning)
            {
                await Task.Delay(1000, token);
                if (_remoteTunnelService.IsRunning && _remoteTunnelService.RemoteUrl is null)
                    RemoteUrlText.Text = "Remote access: waiting for temporary URL...";
            }
        }
        catch (OperationCanceledException) { }

        if (token.IsCancellationRequested) return;
        StartServerButton.IsEnabled = true;
        StopServerButton.IsEnabled = false;
        RemoteAccessCheckBox.IsEnabled = true;
        RemotePasswordBox.IsEnabled = RemoteAccessCheckBox.IsChecked == true;
        ServerStatusText.Text = "Server stopped";
        ServerUrlText.Text = "LAN access: server stopped";
        RemoteUrlText.Text = "Remote access: stopped";
    }

    private void StopServer_Click(object sender, RoutedEventArgs e)
    {
        _statusCancellation?.Cancel();
        _remoteTunnelService.Stop();
        _serverService.Stop();
        StartServerButton.IsEnabled = true;
        StopServerButton.IsEnabled = false;
        RemoteAccessCheckBox.IsEnabled = true;
        RemotePasswordBox.IsEnabled = RemoteAccessCheckBox.IsChecked == true;
        ServerStatusText.Text = "Server stopped";
        ServerUrlText.Text = "LAN access: server stopped";
        RemoteUrlText.Text = "Remote access: stopped";
    }

    private void SaveFolders() => _storageService.Save(_folders);

    private void UpdateStatus()
    {
        StatusText.Text = _folders.Count == 0 ? "No folders selected" : $"{_folders.Count} storage folder(s) selected";
    }
}
