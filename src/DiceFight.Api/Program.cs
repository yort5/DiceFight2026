using DiceFight.Api;

var builder = WebApplication.CreateBuilder(args);

// Cloud Run (and most container platforms) tell the container which port
// to listen on via $PORT. Only override the URL when it's actually set -
// otherwise local `dotnet run` keeps using launchSettings.json's port
// (5284) as normal, since PORT isn't part of a plain dev environment.
var port = Environment.GetEnvironmentVariable("PORT");
if (port is not null)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
});
builder.Services.AddSingleton<GameStore>();

// Game recording (2026-10-04) - on when "GameRecords" names a bucket or a
// local folder (Recording/GameRecordSinks.cs); V2GameStore runs without it.
// Read when the app starts, not here, so test/host overrides apply.
builder.Services.AddSingleton(sp => DiceFight.Api.Recording.GameRecorderSetup.FromConfig(sp));
builder.Services.AddHostedService(sp => sp.GetRequiredService<DiceFight.Api.Recording.GameRecorderSetup>());
// Players (2026-10-10, Accounts/): anonymous per device, optionally a named
// account across devices. Kept wherever game records go.
builder.Services.AddSingleton(sp => new DiceFight.Api.Accounts.PlayerAccounts(
    DiceFight.Api.Recording.GameRecorderSetup.SinkFromConfig(sp), sp.GetRequiredService<ILogger<DiceFight.Api.Accounts.PlayerAccounts>>()));
builder.Services.AddHostedService(sp => sp.GetRequiredService<DiceFight.Api.Accounts.PlayerAccounts>());
builder.Services.AddSingleton(sp => new V2GameStore(
    sp.GetRequiredService<DiceFight.Api.Recording.GameRecorderSetup>().Recorder,
    sp.GetRequiredService<DiceFight.Api.Accounts.PlayerAccounts>()));

// Idle games are dropped from memory (V2GameStore.ForgetIdle).
builder.Services.Configure<GameExpiryOptions>(builder.Configuration.GetSection("GameExpiry"));
builder.Services.AddHostedService<GameSweeper>();

// The Discord bots that lived here from 2026-11-02 moved to their own repo
// (github.com/yort5/churchdiscordbot) on 2026-12-08.

var app = builder.Build();

// Serves the React build (copied into wwwroot by the Dockerfile), plus any
// other static subtree in wwwroot (e.g. /alpha for the v3 prototype), and
// falls back to index.html for any route that isn't an API call or a real
// static file, so client-side routing works on a hard refresh/deep link.
// No CORS policy needed: the API and web client are served from the same
// origin in both this combined deployment and local dev (the Vite dev
// server proxies /api to this process instead of calling it cross-origin).
//
// The explicit UseRouting() below is load-bearing, not decorative. Without
// it, ASP.NET Core auto-inserts routing at the very START of the pipeline
// the moment ANY Map*() call exists anywhere in this file - regardless of
// where that Map*() call is textually written, so moving UseStaticFiles
// above MapControllers()/MapFallbackToFile() (tried first, didn't help)
// changes nothing. That auto-inserted routing matches MapFallbackToFile's
// endpoint against every extension-less path (by design - a real static
// file WITH an extension, e.g. /alpha/index.html, was never affected,
// which is why only extension-less nested paths broke). Once an endpoint
// is matched, StaticFileMiddleware/DefaultFilesMiddleware deliberately
// defer to it and skip serving even when the real file exists - so /alpha
// and /alpha/ silently fell through to the SPA's own root index.html.
// Calling UseRouting() explicitly HERE, after static files, makes routing
// run only for requests static files didn't already short-circuit -
// confirmed against a minimal repro before touching this file for real.
// Found 2026-09-03 verifying the v3 prototype's /alpha deploy.
// Caching (2026-12-24, user: the iPhone home-screen app kept showing the
// page from before an update). The HTML went out with no Cache-Control, so
// browsers guessed how long it stayed fresh - and an installed iOS web app
// held on to the old page and the old bundle it names. The HTML now says
// "check every time" (no-cache: a 304 when unchanged); Vite's /assets/
// files have a content hash in their names, so they can be kept forever.
static void CacheHeaders(Microsoft.AspNetCore.StaticFiles.StaticFileResponseContext ctx)
{
    var headers = ctx.Context.Response.Headers;
    if (ctx.Context.Request.Path.StartsWithSegments("/assets"))
        headers.CacheControl = "public, max-age=31536000, immutable";
    else if (ctx.File.Name.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || ctx.File.Name.EndsWith(".webmanifest", StringComparison.OrdinalIgnoreCase))
        headers.CacheControl = "no-cache";
}
var staticFiles = new StaticFileOptions { OnPrepareResponse = CacheHeaders };

app.UseDefaultFiles();
app.UseStaticFiles(staticFiles);
app.UseRouting();

// Converts the engine's validation exceptions into HTTP responses instead
// of raw 500s - TurnEngine/CombatEngine throw InvalidOperationException
// liberally for illegal actions (wrong step, insufficient energy, etc.).
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    // Seat problems are their own thing: 401 means "you did not prove
    // which side you are", 403 means "you did, and it is not your move" -
    // a distinction the client needs, since only the first is worth
    // asking the player to re-open their invite link over.
    catch (SeatRequiredException ex)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
    catch (NotYourTurnException ex)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
    catch (InvalidOperationException ex)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
    catch (KeyNotFoundException ex)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        await context.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
});

// Who's playing (X-Player-Token), for the controllers - after the handler
// above so a storage hiccup reading a player still answers in JSON.
app.UseMiddleware<DiceFight.Api.Accounts.PlayerTokenMiddleware>();

app.MapControllers();
app.MapFallbackToFile("index.html", staticFiles);

app.Run();

// For the in-process HTTP tests (WebApplicationFactory<Program>).
public partial class Program;
