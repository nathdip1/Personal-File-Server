
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using PersonalFileServer.Desktop.Features.Storage;

namespace PersonalFileServer.Desktop;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<StorageFolder> _folders = [];

    private readonly StorageConfigurationService _storageService = new();

    public MainWindow()
    {
        InitializeComponent();

        FolderList.ItemsSource = _folders;

        LoadFolders();
        UpdateStatus();
    }

    private void LoadFolders()
    {
        foreach (var folder in _storageService.Load())
        {
            _folders.Add(folder);
        }
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select a storage folder",
            Multiselect = false
        };

        bool? result = dialog.ShowDialog();

        if (result != true)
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

            return;
        }

        string folderName = Path.GetFileName(
            selectedPath.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar));

        _folders.Add(new StorageFolder
        {
            Name = string.IsNullOrEmpty(folderName)
                ? selectedPath
                : folderName,

            Path = selectedPath
        });

        SaveFolders();
        UpdateStatus();
    }

    private void RemoveFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element &&
            element.DataContext is StorageFolder folder)
        {
            _folders.Remove(folder);

            SaveFolders();
            UpdateStatus();
        }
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
