using fileDAGService;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: false);

// set paths
string? processorTypeName = builder.Configuration["ProcessorSettings:ProcessorType"];
string? cachePath = builder.Configuration["ProcessorSettings:CachePath"];
List<string> otherSettings = builder.Configuration.GetSection("ProcessorSettings:OtherSettings").Get<List<string>>() ?? [];

if(string.IsNullOrWhiteSpace(processorTypeName))
    throw new InvalidOperationException("Set ProcessorSettings:ProcessorType in appsettings.Local.json.");
if (string.IsNullOrWhiteSpace(cachePath))
    throw new InvalidOperationException("Set ProcessorSettings:CachePath in appsettings.Local.json.");

Type processorType = Type.GetType(processorTypeName, throwOnError: true)!;

FileProcessorBase processor = (FileProcessorBase)Activator.CreateInstance(
    processorType,
    cachePath,
    otherSettings,
    1_000,
    1_000
)!;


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
        scannedFiles = processor.FileCount(),
        elapsedSeconds = (int)(DateTime.UtcNow - buildStatus.StartedUtc).TotalSeconds,
        error = buildStatus.Error
    });
});

app.MapGet("/", () => "Hello World!");

app.MapGet("/status", () => Results.Ok(new
{
    state = buildStatus.State.ToString(),
    loadedFiles = processor.FileCount()
}));

app.MapPost("/save", async Task<IResult> () =>
{
    if (!await saveLock.WaitAsync(0))
        return Results.Conflict("A save is already running.");
    try
    {
        await Task.Run(processor.Save);
        return Results.Ok($"Saved {processor.FileCount()} files.");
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
        processor.InitialRun();
        buildStatus.MarkReady();
        app.Logger.LogInformation("Initial run loaded {FileCount} files", processor.FileCount());
    }
    catch (Exception ex)
    {
        buildStatus.MarkFailed(ex);
        app.Logger.LogError(ex, "Initial run failed");
    }
});


app.Run();
