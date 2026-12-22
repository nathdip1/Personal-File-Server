using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using PersonalFileServer.Desktop.Features.Storage;
using PersonalFileServer.Desktop.Features.Server;

namespace PersonalFileServer.Desktop;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<StorageFolder> _folders = [];
    private readonly StorageConfigurationService _storageService = new();
    private readonly LanServerService _serverService = new();

    public MainWindow()
    {
        InitializeComponent();
        FolderList.ItemsSource = _folders;
        LoadFolders();
        UpdateStatus();
        Closed += (_, _) => _serverService.Dispose();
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

    private void StartServer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _serverService.Start();
            StartServerButton.IsEnabled = false;
            StopServerButton.IsEnabled = true;
            ServerStatusText.Text = "Starting server...";
            ServerUrlText.Text = _serverService.LocalUrl is string url
                ? $"Open on another device: {url}"
                : "Server started. No active IPv4 address was detected.";
            _ = RefreshServerStatusAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Unable to start server", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task RefreshServerStatusAsync()
    {
        await Task.Delay(1500);
        if (_serverService.IsRunning)
        {
            ServerStatusText.Text = "Server process is running";
            return;
        }
        StartServerButton.IsEnabled = true;
        StopServerButton.IsEnabled = false;
        ServerStatusText.Text = "Server stopped";
        ServerUrlText.Text = "The web server process exited. Check the project build/output.";
    }

    private void StopServer_Click(object sender, RoutedEventArgs e)
    {
        _serverService.Stop();
        StartServerButton.IsEnabled = true;
        StopServerButton.IsEnabled = false;
        ServerStatusText.Text = "Server stopped";
        ServerUrlText.Text = "Start the server to show the LAN address.";
    }

    private void SaveFolders() => _storageService.Save(_folders);

    private void UpdateStatus()
    {
        StatusText.Text = _folders.Count == 0 ? "No folders selected" : $"{_folders.Count} storage folder(s) selected";
    }
}
