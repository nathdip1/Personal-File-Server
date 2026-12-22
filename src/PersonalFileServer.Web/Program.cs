using System.Net;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using PersonalFileServer.Web.Features.Library;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<StorageLibraryService>();
builder.Services.AddControllers();

// LAN is reachable by devices on the local network. The remote-only listener
// is bound to loopback so only the local Cloudflare Tunnel process can reach it.
builder.WebHost.ConfigureKestrel(options =>
{
    // LAN listener: accessible to devices on the local network.
    options.ListenAnyIP(5049);

    // Remote listener: accessible only from this PC.
    options.Listen(IPAddress.Loopback, 5050);
});

var app = builder.Build();

var remoteSessions = new ConcurrentDictionary<string, DateTimeOffset>();
string? remotePassword = Environment.GetEnvironmentVariable("PFS_REMOTE_PASSWORD");

app.Use(async (context, next) =>
{
    // Requests arriving on the LAN listener never pass through the password gate.
    if (context.Connection.LocalPort != 5050)
    {
        await next();
        return;
    }

    if (string.IsNullOrWhiteSpace(remotePassword))
    {
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        await context.Response.WriteAsync("Remote access is not enabled for this server session.");
        return;
    }

    string path = context.Request.Path.Value ?? "/";

    if (HttpMethods.IsPost(context.Request.Method) &&
        path.Equals("/remote-auth/login", StringComparison.OrdinalIgnoreCase))
    {
        var form = await context.Request.ReadFormAsync();
        string suppliedPassword = form["password"].ToString();
        byte[] expected = Encoding.UTF8.GetBytes(remotePassword);
        byte[] supplied = Encoding.UTF8.GetBytes(suppliedPassword);

        bool valid = expected.Length == supplied.Length &&
            CryptographicOperations.FixedTimeEquals(expected, supplied);

        if (!valid)
        {
            context.Response.Redirect("/remote-login.html?error=1");
            return;
        }

        string token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        remoteSessions[token] = DateTimeOffset.UtcNow.AddHours(12);

        context.Response.Cookies.Append("pfs_remote_session", token, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            MaxAge = TimeSpan.FromHours(12)
        });

        context.Response.Redirect("/");
        return;
    }

    if (path.Equals("/remote-login.html", StringComparison.OrdinalIgnoreCase))
    {
        await next();
        return;
    }

    if (path.Equals("/remote-auth/logout", StringComparison.OrdinalIgnoreCase) &&
        HttpMethods.IsPost(context.Request.Method))
    {
        if (context.Request.Cookies.TryGetValue("pfs_remote_session", out string? logoutToken))
            remoteSessions.TryRemove(logoutToken, out _);

        context.Response.Cookies.Delete("pfs_remote_session", new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/"
        });
        context.Response.Redirect("/remote-login.html");
        return;
    }

    bool authenticated = context.Request.Cookies.TryGetValue(
        "pfs_remote_session", out string? sessionToken) &&
        sessionToken is not null &&
        remoteSessions.TryGetValue(sessionToken, out DateTimeOffset expires) &&
        expires > DateTimeOffset.UtcNow;

    if (!authenticated)
    {
        if (sessionToken is not null)
            remoteSessions.TryRemove(sessionToken, out _);

        context.Response.Redirect("/remote-login.html");
        return;
    }

    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();

app.MapGet("/api/library/folders",
    (StorageLibraryService library) => Results.Ok(library.GetFolders()));

app.MapGet("/api/library/folders/{folderIndex:int}/search",
    (int folderIndex, string query, StorageLibraryService library) =>
    {
        try { return Results.Ok(library.SearchItems(folderIndex, query)); }
        catch (ArgumentOutOfRangeException) { return Results.NotFound("Storage location not found."); }
        catch (DirectoryNotFoundException ex) { return Results.NotFound(ex.Message); }
        catch (UnauthorizedAccessException) { return Results.Problem("Unable to search this storage location."); }
        catch (IOException) { return Results.Problem("Unable to search this storage location."); }
    });

app.MapGet("/api/library/folders/{folderIndex:int}/items",
    (int folderIndex, string? path, StorageLibraryService library) =>
    {
        try { return Results.Ok(library.GetItems(folderIndex, path)); }
        catch (ArgumentOutOfRangeException) { return Results.NotFound("Storage location not found."); }
        catch (DirectoryNotFoundException ex) { return Results.NotFound(ex.Message); }
        catch (ArgumentException ex) { return Results.BadRequest(ex.Message); }
        catch (UnauthorizedAccessException) { return Results.Problem("Unable to access this storage location."); }
        catch (IOException) { return Results.Problem("Unable to read this storage location."); }
    });

app.Run();
