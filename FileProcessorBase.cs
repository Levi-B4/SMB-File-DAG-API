namespace fileDAGService;

public abstract class FileProcessorBase(
    string cachePath, 
    List<string>? otherSettings = null, 
    int expectedFileCount = 1_000, 
    int expectedEdgeCount = 1_000)
{ 
    protected string CachePath { get; } = cachePath;
    protected List<string> OtherSettings { get; } = otherSettings ?? [];
    protected readonly GraphStore graph = new(cachePath, expectedFileCount, expectedEdgeCount);
    protected string RootFullPath { get; set; } = "";
    protected readonly List<string> otherSettings = otherSettings ?? [];
    public abstract void InitialRun();
    public abstract void Save();
    public abstract void Update();
    public abstract List<string> ProcessRoot();

    public abstract List<string> ProcessFile(string path, uint fileSize);

    public int FileCount() => graph.FileCount();

}