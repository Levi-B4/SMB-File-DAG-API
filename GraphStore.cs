using System.ComponentModel;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Runtime.CompilerServices;

namespace fileDAGService;

internal class GraphStore
{
    private enum Categories
    {
        a,
        b,
        c,
        d,
        e,
        f,
        g,
        h,
        i,
        j
    }
    const int CacheHeaderByteSize = 17; // cacheID(4), cacheVersion(1), nFiles(4), nDir(4), nEdges(4)
    const uint CacheID = 0x4956454C; // "LEVI"
    const byte CacheVersion = 1;
    const int MaxNameChars = 256;
    
    private readonly string cachePath;
    private readonly string targetDirectoryPath;

    // add new files to the end, deleted files are removed in place until downtime for update
    // files[category][localID] = file meta
    private List<FileMetaData>[] files = new List<FileMetaData>[Enum.GetValues<Categories>().Length];
    private List<DirectoryMetaData> directories = [];

    // offset list of parent egdes with a list used as an offset key.
    // parentEdgeOffset[source_category][source_localID] = source parent list starting index
    // parentEdgeOffset[source_category][source_localID + 1] = source parent list ending index
    // edgesToParents[index] = ID of parent
    private List<int>[] parentEdgeOffset = new List<int>[Enum.GetValues<Categories>().Length]; // last index will be the last index of edgesToParents
    private List<FileID> edgesToParents = [];

    // same as parent lists
    private List<int>[] childEdgeOffset = new List<int>[Enum.GetValues<Categories>().Length]; // last index will be the last index of edgesToChildren
    private List<FileID> edgesToChildren = [];


    // dict to quickly find new edges, to be searched after the above static lists. This should stay small so should not matter as much.
    // this will be a log to quickly change and use for updates during downtime
    private Dictionary<FileID, List<FileID>> addedParentEdges = [];
    private Dictionary<FileID, List<FileID>> addedChildEdges = [];


    // quick access to find strings and ID's to correlate each link file/directory to its ID
    private Dictionary<string, FileID> fileNameToId = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, int> directoryNametoIndex= new(StringComparer.OrdinalIgnoreCase);
    private List<string>[] fileIDToName = new List<string>[Enum.GetValues<Categories>().Length];
    private List<string> directoryIndexToName = [];



    internal GraphStore(string cachePath, string targetDirectoryPath)
    {
        this.cachePath = cachePath;
        this.targetDirectoryPath = targetDirectoryPath;

        for (int i = 0; i < files.Length; i++)
        {
            files[i] = [];
            fileIDToName[i] = [];
            childEdgeOffset[i] = [];
            parentEdgeOffset[i] = [];
        }
    }

    internal int ScannedFiles
    {
        get
        {
            int total = 0;
            for (int i = 0; i < files.Length; i ++)
            {
                total += files[i].Count;
            }
            return total;
        }
    }

    internal int ScannedDirectories => directories.Count;

    internal void InitialRun()
    {
        bool isCached = LoadCache();

        if (isCached)
        {
            Update();
            return;
        }
            
        DirectoryInfo dirInfo = new(targetDirectoryPath);
        int fileCount = 0;
        int directoryCount = 0;

        foreach (FileSystemInfo entry in dirInfo.EnumerateFileSystemInfos())
        {

            if (entry is FileInfo file)
            {
                System.Diagnostics.Debug.Assert(file.Name.Length <= MaxNameChars);

                int category = 0;

                FileMetaData meta = new(file);
                FileID id = new(category, fileCount);

                files[category].Add(meta);
                fileNameToId.Add(file.Name, id);
                fileIDToName[id.Category].Add(file.Name);


                fileCount++;
            }
            else if (entry is DirectoryInfo dir)
            {
                DirectoryMetaData meta = new(dir);

                directories.Add(meta);
                directoryNametoIndex.Add(dir.Name, directoryCount);
                directoryIndexToName.Add(dir.Name);

                
                directoryCount++;
            }
            else
            {
                throw new ArgumentException($"Unsupported FileSystemInfo type: {entry.GetType().Name}", nameof(entry));
            }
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
            writer.Write(CacheID);
            writer.Write(CacheVersion);
            
            int totalFiles = 0;
            for (int i = 0; i < files.Length; i++)
                totalFiles += files[i].Count;
            writer.Write((uint)totalFiles);
            
            writer.Write((uint)directories.Count);
            writer.Write((uint)edgesToChildren.Count);

            // 2. Write File Categories
            for (int cat = 0; cat < files.Length; cat++)
            {
                List<FileMetaData> metas = files[cat];
                List<string> names = fileIDToName[cat];
                System.Diagnostics.Debug.Assert(metas.Count == names.Count);

                writer.Write((uint)metas.Count);
                writer.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(metas)));
                foreach (string name in names)
                    writer.Write(name); // 7-bit length prefix, UTF8
            }

            // 3. Write Directories
            writer.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(directories)));
            foreach (string name in directoryIndexToName)
                writer.Write(name);

            // 4. Write Edges
            for (int cat = 0; cat < files.Length; cat++)
            {
                List<int> offsets = childEdgeOffset[cat];

                writer.Write((uint)offsets.Count);
                writer.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(offsets)));
            }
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

            int nFiles = checked((int)reader.ReadUInt32());
            int nDirs  = checked((int)reader.ReadUInt32());
            int nEdges = checked((int)reader.ReadUInt32());

            Console.WriteLine($"nFiles:{nFiles}, nDirs:{nDirs}, nEdges:{nEdges} ");

            Clear();

            fileNameToId.EnsureCapacity(nFiles);
            directoryNametoIndex.EnsureCapacity(nDirs);
            directoryIndexToName.EnsureCapacity(nDirs);

            // 2. File categories
            int totalFiles = 0;
            for (int cat = 0; cat < files.Length; cat++)
            {
                // 2.a read metadata
                int count = checked((int)reader.ReadUInt32());
                ReadInto(fs, files[cat], count);

                // 2.b read names
                List<string> names = fileIDToName[cat];
                names.EnsureCapacity(count);
                for (int i = 0; i < count; i++)
                {
                    string name = reader.ReadString();
                    names.Add(name);
                    fileNameToId.Add(name, new FileID(cat, i));
                }
                totalFiles += count;
            }
            Console.WriteLine(totalFiles);
            if (totalFiles != nFiles)
            {
                // TODO: fix silent throws for ASP.NET, need more catches
                throw new InvalidDataException($"File count does not match header.\n header: {nFiles}, cached: {totalFiles}");
            }
            // 3. Directories
                // 3.a read meta data 
            ReadInto(fs, directories, nDirs);
            
                // 3.b read names
            for (int i = 0; i < nDirs; i++)
            {
                string name = reader.ReadString();
                directoryIndexToName.Add(name);
                directoryNametoIndex.Add(name, i);
            }

            // 4. Edges
            for (int cat = 0; cat < files.Length; cat++)
            {
                int count = checked((int)reader.ReadUInt32());
                ReadInto(fs, childEdgeOffset[cat], count);
            }
            ReadInto(fs, edgesToChildren, nEdges);

            // 5. Ensure whole file was used
            if (fs.Position != fs.Length)
                throw new InvalidDataException("Unexpected trailing data.");

            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException
                                    or OverflowException or ArgumentException)
        {
            Clear();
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
        for (int i = 0; i < files.Length; i++)
        {
            files[i].Clear();
            fileIDToName[i].Clear();
            childEdgeOffset[i].Clear();
            parentEdgeOffset[i].Clear();
        }
        directories.Clear();
        directoryIndexToName.Clear();
        edgesToChildren.Clear();
        edgesToParents.Clear();
        addedParentEdges.Clear();
        addedChildEdges.Clear();
        fileNameToId.Clear();
        directoryNametoIndex.Clear();
    }

    internal void Update()
    {
        /*
        Optimize()
        SaveCache() // put a changing flag at the top maybe in case of network error or crash
        isChanging = true;

        toUpdate = List<FileID>

        meta = read directory meta

        for current each meta
            id = nameToID(fileName)
            if(id not in nameToID){
                continue (they will get caught if used by one of the updated files)
            }

            oldMeta = files[id.category][id.index]
            if current != oldMeta{
                oldMeta = current;
                toUpdate = List<FileID>
            }


            ******* not done
        

        isChanging = false;
        */

    }


    // ToDo: get slow working version first
    internal void Optimize()
    {
        
    }
}
