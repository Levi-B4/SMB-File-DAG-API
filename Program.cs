using fileDAGService;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: false);

// set paths
string? targetDir = builder.Configuration["GraphStore:TargetDirectoryPath"];
string? cachePath = builder.Configuration["GraphStore:CachePath"];
if (string.IsNullOrWhiteSpace(targetDir) || string.IsNullOrWhiteSpace(cachePath))
    throw new InvalidOperationException("Set GraphStore:TargetDirectoryPath and GraphStore:CachePath in appsettings.Local.json.");

GraphStore store = new(cachePath, targetDir);
BuildStatus buildStatus = new();
SemaphoreSlim saveLock = new(1, 1);

var app = builder.Build();

app.Use(async (context, next) =>
{
    if (buildStatus.State == BuildState.Ready)
    {
        await next();
        return;
    }

    context.Response.StatusCode = buildStatus.State == BuildState.Failed
        ? StatusCodes.Status500InternalServerError
        : StatusCodes.Status503ServiceUnavailable;
    context.Response.Headers.RetryAfter = "5";

    await context.Response.WriteAsJsonAsync(new
    {
        state = buildStatus.State.ToString(),
        scannedFiles = store.ScannedFiles,
        elapsedSeconds = (int)(DateTime.UtcNow - buildStatus.StartedUtc).TotalSeconds,
        error = buildStatus.Error
    });
});

app.MapGet("/", () => "Hello World!");

app.MapGet("/status", () => Results.Ok(new { state = buildStatus.State.ToString() }));

app.MapPost("/save", async Task<IResult> () =>
{
    if (!await saveLock.WaitAsync(0))
        return Results.Conflict("A save is already running.");
    try
    {
        await Task.Run(store.SaveCache);
        return Results.Ok($"Saved {store.ScannedFiles} files and {store.ScannedDirectories} directories.");
    }
    finally
    {
        saveLock.Release();
    }
});


_ = Task.Run(() =>
{
    try
    {
        store.InitialRun();
        buildStatus.MarkReady();
    }
    catch (Exception ex)
    {
        buildStatus.MarkFailed(ex);
        app.Logger.LogError(ex, "Initial run failed");
    }
});


app.Run();
