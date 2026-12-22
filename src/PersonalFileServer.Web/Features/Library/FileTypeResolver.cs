
namespace PersonalFileServer.Web.Features.Library;

public class FileTypeResolver
{
    private static readonly Dictionary<string, string> MimeTypes =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png",
            [".gif"] = "image/gif",
            [".webp"] = "image/webp",
            [".svg"] = "image/svg+xml",
            [".bmp"] = "image/bmp",
            [".ico"] = "image/x-icon",

            [".mp4"] = "video/mp4",
            [".webm"] = "video/webm",
            [".ogv"] = "video/ogg",
            [".mov"] = "video/quicktime",

            [".mp3"] = "audio/mpeg",
            [".wav"] = "audio/wav",
            [".ogg"] = "audio/ogg",
            [".m4a"] = "audio/mp4",
            [".aac"] = "audio/aac",
            [".flac"] = "audio/flac",

            [".pdf"] = "application/pdf",
            [".txt"] = "text/plain",
            [".csv"] = "text/csv",
            [".json"] = "application/json",
            [".xml"] = "application/xml",
            [".html"] = "text/html",
            [".htm"] = "text/html",
            [".css"] = "text/css",
            [".js"] = "text/javascript",
            [".md"] = "text/markdown"
        };

    private static readonly HashSet<string> PreviewableExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".gif", ".webp",
            ".svg", ".bmp", ".ico",

            ".mp4", ".webm", ".ogv",

            ".mp3", ".wav", ".ogg", ".m4a", ".aac", ".flac",

            ".pdf",

            ".txt", ".csv", ".json", ".xml",
            ".html", ".htm", ".css", ".js", ".md"
        };

    public string GetContentType(string filePath)
    {
        string extension = Path.GetExtension(filePath);

        return MimeTypes.TryGetValue(extension, out string? contentType)
            ? contentType
            : "application/octet-stream";
    }

    public bool CanPreview(string filePath)
    {
        return PreviewableExtensions.Contains(
            Path.GetExtension(filePath));
    }
}
