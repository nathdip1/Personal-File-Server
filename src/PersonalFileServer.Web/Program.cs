
using PersonalFileServer.Web.Features.Library;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<StorageLibraryService>();

builder.Services.AddControllers();

// Listen on all network interfaces so devices on the same LAN can connect.
builder.WebHost.UseUrls("http://0.0.0.0:5049");

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapControllers();

app.MapGet("/api/library/folders",
    (StorageLibraryService library) =>
    {
        return Results.Ok(library.GetFolders());
    });

app.MapGet("/api/library/folders/{folderIndex:int}/search",
    (int folderIndex,
     string query,
     StorageLibraryService library) =>
    {
        try
        {
            return Results.Ok(library.SearchItems(folderIndex, query));
        }
        catch (ArgumentOutOfRangeException)
        {
            return Results.NotFound("Storage location not found.");
        }
        catch (DirectoryNotFoundException ex)
        {
            return Results.NotFound(ex.Message);
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Problem("Unable to search this storage location.");
        }
        catch (IOException)
        {
            return Results.Problem("Unable to search this storage location.");
        }
    });

app.MapGet("/api/library/folders/{folderIndex:int}/items",
    (int folderIndex,
     string? path,
     StorageLibraryService library) =>
    {
        try
        {
            return Results.Ok(library.GetItems(folderIndex, path));
        }
        catch (ArgumentOutOfRangeException)
        {
            return Results.NotFound("Storage location not found.");
        }
        catch (DirectoryNotFoundException ex)
        {
            return Results.NotFound(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(ex.Message);
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Problem(
                "Unable to access this storage location.");
        }
        catch (IOException)
        {
            return Results.Problem(
                "Unable to read this storage location.");
        }
    });

app.Run();
