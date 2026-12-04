namespace fileDAGService;

internal class GraphStore
{
    private enum Categories
    {
        a,
        b,
        c,
        d,
        e
    }

    private readonly string cachePath;
    private readonly string targetDirectoryPath;

    private List<FileMetaData>[] files = new List<FileMetaData> [Enum.GetValues<Categories>().Length];  // add new files to the end, deleted files are removed in place until downtime for update


    // first num_files entries are offesets to the edges, following entries are all edges
    private List<int> edgesToParents = new();
    private List<int> edgesToChildren = new();

    // create log for adds and deletions for fast access until downtime where cache can be created and the data can be condensed again
    // ToDo: not sure of data struct yet

    private Dictionary<string, FileID> stringDict = new();
    private Dictionary<FileID, string> iDDict = new();


    internal GraphStore(string cachePath, string targetDirectoryPath)
    {
        this.cachePath = cachePath;
        this.targetDirectoryPath = targetDirectoryPath;

        for (int i = 0; i < files.Length; i++)
        {
            files[i] = [];
        }
    }
}
