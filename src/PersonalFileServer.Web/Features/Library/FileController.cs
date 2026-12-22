
using Microsoft.AspNetCore.Mvc;

namespace PersonalFileServer.Web.Features.Library;

[ApiController]
[Route("api/library")]
public class FileController : ControllerBase
{
    private readonly StorageLibraryService _library;
    private readonly FileTypeResolver _fileTypes;

    public FileController(StorageLibraryService library)
    {
        _library = library;
        _fileTypes = new FileTypeResolver();
    }

    [HttpGet("folders/{folderIndex:int}/file")]
    public IActionResult Preview(
        int folderIndex,
        [FromQuery] string path)
    {
        return SendFile(folderIndex, path, download: false);
    }

    [HttpGet("folders/{folderIndex:int}/download")]
    public IActionResult Download(
        int folderIndex,
        [FromQuery] string path)
    {
        return SendFile(folderIndex, path, download: true);
    }

    private IActionResult SendFile(
        int folderIndex,
        string path,
        bool download)
    {
        try
        {
            string fullPath = _library.GetFilePath(
                folderIndex,
                path);

            string contentType =
                _fileTypes.GetContentType(fullPath);

            string fileName = Path.GetFileName(fullPath);

            var stream = new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);

            Response.Headers["X-Content-Type-Options"] = "nosniff";

            return File(
                stream,
                contentType,
                download ? fileName : null,
                enableRangeProcessing: true);
        }
        catch (ArgumentOutOfRangeException)
        {
            return NotFound("Storage location not found.");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (FileNotFoundException)
        {
            return NotFound("File not found.");
        }
        catch (DirectoryNotFoundException)
        {
            return NotFound("Storage location is unavailable.");
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(403, "Access to this file is unavailable.");
        }
        catch (IOException)
        {
            return StatusCode(500, "Unable to read this file.");
        }
    }
}
