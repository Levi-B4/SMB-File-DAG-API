using System.ComponentModel;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Runtime.CompilerServices;

namespace fileDAGService;

public class GraphStore
{
    const int CacheHeaderByteSize = 13; // cacheID(4), cacheVersion(1), nFiles(4), nEdges(4)
    const uint CacheID = 0x4956454C; // "LEVI"
    const byte CacheVersion = 1;
    const int MaxNameChars = 256;
    
    private readonly string cachePath;

    // add new files to the end, deleted files are removed in place until downtime for update
    private List<FileMetaData> fileMetas = [];
    private List<string> fileNames = [];
    private Dictionary<string, int> nameToId = new(StringComparer.OrdinalIgnoreCase);

    // offset list of child egdes with a list used as an offset key.
        // childEdgeOffsets[sourceParentIndex] = sourceParent edge list starting index
        // childEdgeOffsets[sourceParentIndex + 1] = sourceParent edge list ending index
        // edgesToChildren[] = ID of child
    private List<int> childEdgeOffsets = []; // last index will be the last index of edgesToChildren
    private List<int> edgesToChildren = [];

    // same as child lists
    private List<int> parentEdgeOffsets = []; // last index will be the last index of edgesToParents
    private List<int> edgesToParents = [];
    

    // dict to quickly find new edges, to be searched after the above static lists. This should stay small so should not matter as much.
    // this will be a log to quickly change and use for updates during downtime
    private Dictionary<int, List<int>> addedParentEdges = [];
    private Dictionary<int, List<int>> addedChildEdges = [];

    internal int FileCount() => fileMetas.Count;

    internal GraphStore(string cachePath, int expectedFileCount, int expectedEdgeCount)
    {
        this.cachePath = cachePath;

        fileMetas.EnsureCapacity(expectedFileCount);
        fileNames.EnsureCapacity(expectedFileCount);
        nameToId.EnsureCapacity(expectedFileCount);

        parentEdgeOffsets.EnsureCapacity(expectedFileCount + 1);
    }

    internal void StoreFiles(List<FileSystemInfo> files)
    {

    }
    
    internal void StoreFile(FileInfo file)
    {
        System.Diagnostics.Debug.Assert(file.Name.Length <= MaxNameChars);

        FileMetaData meta = new(file);
        int id = fileMetas.Count;
        fileMetas.Add(meta);
        nameToId.Add(file.Name, id);
        fileNames.Add(file.Name);
    }

    internal void InitialRun()
    {
        bool isCached = LoadCache();

        if (isCached)
        {
            Update();
            return;
        }
    }

    internal void SaveCache()
    {
        Optimize();

        const int BufferSize = 1024 * 1024; // 1 MB
        string tempPath = cachePath + ".tmp";
        using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize))
        using (var writer = new BinaryWriter(fs, Encoding.UTF8, leaveOpen: false))
        {
            // 1. Write Header
            System.Diagnostics.Debug.Assert(fileMetas.Count == fileNames.Count);

            writer.Write(CacheID);
            writer.Write(CacheVersion);
            writer.Write((uint)fileMetas.Count);
            writer.Write((uint)edgesToChildren.Count);

            // 2. write metas
            writer.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(fileMetas)));
            
            // 3. write names
            foreach (string name in fileNames)
                writer.Write(name); // 7-bit length prefix, UTF8

            // 4. Write Edges
            writer.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(childEdgeOffsets)));
            writer.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(edgesToChildren)));

            // flush Write
            writer.Flush();
            fs.Flush(flushToDisk: true);
        }

        File.Move(tempPath, cachePath, overwrite: true);
    }

    internal bool LoadCache()
    {
        if (!File.Exists(cachePath)) return false;

        try
        {
            const int BufferSize = 1024 * 1024; // 1 MB
            using var fs = new FileStream(cachePath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize);
            using var reader = new BinaryReader(fs, Encoding.UTF8, leaveOpen: false);

            // 1. Header
            if (fs.Length < CacheHeaderByteSize) return false;

            if (reader.ReadUInt32() != CacheID) return false;
            if (reader.ReadByte() != CacheVersion) return false;
            int nFiles = (int)checked(reader.ReadUInt32());
            int nEdges = (int)checked(reader.ReadUInt32());

            Console.WriteLine($"nFiles:{nFiles}, nEdges:{nEdges} ");

            Clear();

            // 2.a read metadata
            ReadInto(fs, fileMetas, nFiles);

            // 2.b read names
            fileNames.EnsureCapacity(nFiles);
            nameToId.EnsureCapacity(nFiles);
            for (int i = 0; i < nFiles; i++)
            {
                string name = reader.ReadString();
                fileNames.Add(name);
                nameToId.Add(name, i);
            }

            // 3. read edges
            /****** changing count for testing *****/
            nFiles = -1;     //***********************************       
            ReadInto(fs, childEdgeOffsets, nFiles + 1);
            ReadInto(fs, edgesToChildren, nEdges);

            // 4. Ensure whole file was used
            if (fs.Position != fs.Length)
                throw new InvalidDataException("Unexpected trailing data.");

            CreateParentsEdges();

            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException
                                    or OverflowException or ArgumentException)
        {
            Clear();
            Console.WriteLine(ex.Message);
            return false;
        }
    }

    private static void ReadInto<T>(Stream stream, List<T> list, int count) where T : unmanaged
    {
        // check that the file has enugh bytes
        long needed = (long)count * Unsafe.SizeOf<T>();
        if (needed > stream.Length - stream.Position)
            throw new InvalidDataException("Cache is truncated or the count is corrupt.");

        CollectionsMarshal.SetCount(list, count);
        stream.ReadExactly(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(list)));
    }

    private void Clear()
    {        
        fileMetas.Clear();
        fileNames.Clear();
        
        childEdgeOffsets.Clear();
        parentEdgeOffsets.Clear();
        edgesToChildren.Clear();
        edgesToParents.Clear();

        addedParentEdges.Clear();
        addedChildEdges.Clear();
        
        nameToId.Clear();
    }

    internal void Update()
    {
        Optimize();
    }


    // ToDo: get slow working version first
    internal void Optimize()
    {

    }


    internal void CreateParentsEdges()
    {
        return;
    }
}
