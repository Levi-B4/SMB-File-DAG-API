namespace fileDAGService;

internal enum BuildState { Running, Ready, Failed }

internal class BuildStatus
{
    private int state = (int)BuildState.Running;
    private string? error;

    public DateTime StartedUtc { get; } = DateTime.UtcNow;

    public BuildState State => (BuildState)Volatile.Read(ref state);
    public string? Error => Volatile.Read(ref error);

    public void MarkReady() => Volatile.Write(ref state, (int)BuildState.Ready);

    public void MarkFailed(Exception ex)
    {
        Volatile.Write(ref error, ex.Message);
        Volatile.Write(ref state, (int)BuildState.Failed);
    }
}