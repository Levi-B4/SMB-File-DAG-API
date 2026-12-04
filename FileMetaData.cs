using System.Runtime.InteropServices;

namespace fileDAGService;


[StructLayout(LayoutKind.Sequential, Size = 10)]
internal struct FileMetaData
{
    public const int HeaderByteSize = 0;
    public const uint MaxFileSize = 0;
    public const ulong MaxTimestamp = 0;
    
    private uint meta; // [0] isRemoved(1), [1] isDir(1), [2] FileSize(30)
    private uint timestamp_a; // [0] timestamp(32)
    private ushort timestamp_b; // [0] timestamp(10), [10] reserved(6)
}
