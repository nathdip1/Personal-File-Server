
using System.IO;
using System.Text.Json;

namespace PersonalFileServer.Desktop.Features.Storage;

public class StorageConfigurationService
{
    private readonly string _configurationDirectory;
    private readonly string _configurationFile;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public StorageConfigurationService()
    {
        _configurationDirectory = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "PersonalFileServer");

        _configurationFile = Path.Combine(
            _configurationDirectory,
            "storage.json");
    }

    public List<StorageFolder> Load()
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

    public void Save(IEnumerable<StorageFolder> folders)
    {
        Directory.CreateDirectory(_configurationDirectory);

        string json = JsonSerializer.Serialize(
            folders,
            JsonOptions);

        string temporaryFile = _configurationFile + ".tmp";

        File.WriteAllText(temporaryFile, json);

        File.Move(
            temporaryFile,
            _configurationFile,
            overwrite: true);
    }
}
