
using System.Text.Json;

namespace PersonalFileServer.Web.Features.Library;

public class StorageFolder
{
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
}

public class LibraryItem
{
    public string Name { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public bool IsDirectory { get; set; }
    public long? Size { get; set; }
    public DateTime LastModified { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public bool CanPreview { get; set; }
}

public class StorageLibraryService
{
    private readonly string _configurationFile;

    private readonly FileTypeResolver _fileTypeResolver = new();

    public StorageLibraryService()
    {
        _configurationFile = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "PersonalFileServer",
            "storage.json");
    }

    public List<StorageFolder> GetFolders()
    {
        if (!File.Exists(_configurationFile))
            return [];

        try
        {
            string json = File.ReadAllText(_configurationFile);

            return JsonSerializer.Deserialize<List<StorageFolder>>(
                json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public List<LibraryItem> GetItems(
        int folderIndex,
        string? relativePath = null)
    {
        var folders = GetFolders();

        if (folderIndex < 0 || folderIndex >= folders.Count)
            throw new ArgumentOutOfRangeException(nameof(folderIndex));

        string rootPath = Path.GetFullPath(
            folders[folderIndex].Path);

        if (!Directory.Exists(rootPath))
        {
            throw new DirectoryNotFoundException(
                "The configured storage folder is unavailable.");
        }

        string requestedPath = string.IsNullOrWhiteSpace(relativePath)
            ? rootPath
            : Path.GetFullPath(
                Path.Combine(rootPath, relativePath));

        string rootWithSeparator =
            rootPath.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        bool isRoot = string.Equals(
            requestedPath,
            rootPath,
            StringComparison.OrdinalIgnoreCase);

        bool isInsideRoot = requestedPath.StartsWith(
            rootWithSeparator,
            StringComparison.OrdinalIgnoreCase);

        if (!isRoot && !isInsideRoot)
        {
            throw new ArgumentException(
                "Invalid folder location.");
        }

        if (!Directory.Exists(requestedPath))
        {
            throw new DirectoryNotFoundException(
                "The requested folder does not exist.");
        }

        var items = new List<LibraryItem>();

        foreach (string entry in Directory.EnumerateFileSystemEntries(
                     requestedPath))
        {
            try
            {
                bool isDirectory = Directory.Exists(entry);

                FileSystemInfo info = isDirectory
                    ? new DirectoryInfo(entry)
                    : new FileInfo(entry);

                string entryRelativePath =
                    Path.GetRelativePath(rootPath, entry);

                items.Add(new LibraryItem
                {
                    Name = info.Name,

                    RelativePath = entryRelativePath,

                    IsDirectory = isDirectory,

                    Size = isDirectory
                        ? null
                        : ((FileInfo)info).Length,

                    LastModified = info.LastWriteTime,

                    ContentType = isDirectory
                        ? string.Empty
                        : _fileTypeResolver.GetContentType(entry),

                    CanPreview = !isDirectory &&
                        _fileTypeResolver.CanPreview(entry)
                });
            }
            catch (IOException)
            {
                // Skip entries that cannot currently be read.
            }
            catch (UnauthorizedAccessException)
            {
                // Skip entries that cannot currently be accessed.
            }
        }

        return items
            .OrderByDescending(item => item.IsDirectory)
            .ThenBy(item => item.Name)
            .ToList();
    }

    public string GetFilePath(
        int folderIndex,
        string relativePath)
    {
        var folders = GetFolders();

        if (folderIndex < 0 || folderIndex >= folders.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(folderIndex));
        }

        if (string.IsNullOrWhiteSpace(relativePath))
        {
            throw new ArgumentException(
                "File path is required.");
        }

        string rootPath = Path.GetFullPath(
            folders[folderIndex].Path);

        if (!Directory.Exists(rootPath))
        {
            throw new DirectoryNotFoundException(
                "Storage folder is unavailable.");
        }

        string fullPath = Path.GetFullPath(
            Path.Combine(rootPath, relativePath));

        string rootWithSeparator =
            rootPath.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        bool isInsideRoot = fullPath.StartsWith(
            rootWithSeparator,
            StringComparison.OrdinalIgnoreCase);

        if (!isInsideRoot)
        {
            throw new ArgumentException(
                "Invalid file location.");
        }

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(
                "File not found.");
        }

        return fullPath;
    }
    public List<LibraryItem> SearchItems(int folderIndex, string searchTerm)
    {
        var folders = GetFolders();

        if (folderIndex < 0 || folderIndex >= folders.Count)
            throw new ArgumentOutOfRangeException(nameof(folderIndex));

        if (string.IsNullOrWhiteSpace(searchTerm))
            return [];

        string rootPath = Path.GetFullPath(folders[folderIndex].Path);

        if (!Directory.Exists(rootPath))
            throw new DirectoryNotFoundException(
                "The configured storage folder is unavailable.");

        var results = new List<LibraryItem>();
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            ReturnSpecialDirectories = false
        };

        foreach (string entry in Directory.EnumerateFileSystemEntries(
                     rootPath, "*", options))
        {
            try
            {
                string name = Path.GetFileName(entry);
                if (name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase))
                {
                    bool isDirectory = Directory.Exists(entry);
                    FileSystemInfo info = isDirectory
                        ? new DirectoryInfo(entry)
                        : new FileInfo(entry);

                    results.Add(new LibraryItem
                    {
                        Name = name,
                        RelativePath = Path.GetRelativePath(rootPath, entry),
                        IsDirectory = isDirectory,
                        Size = isDirectory ? null : ((FileInfo)info).Length,
                        LastModified = info.LastWriteTime,
                        ContentType = isDirectory
                            ? string.Empty
                            : _fileTypeResolver.GetContentType(entry),
                        CanPreview = !isDirectory &&
                            _fileTypeResolver.CanPreview(entry)
                    });
                }
            }
            catch (IOException)
            {
                // Skip entries that cannot currently be read.
            }
            catch (UnauthorizedAccessException)
            {
                // Skip entries that cannot currently be accessed.
            }
        }

        return results
            .OrderByDescending(item => item.IsDirectory)
            .ThenBy(item => item.Name)
            .ToList();
    }

}
