using System.Runtime.InteropServices;

namespace fileDAGService;


[StructLayout(LayoutKind.Sequential, Size = 10)]
internal struct FileMetaData
{
    public const int HeaderByteSize = 0;
    public const uint MaxFileSize = 0;
    public const ulong MaxTimestamp = 0;
    
    private uint meta;
    private uint timestamp_a;
    private ushort timestamp_b;

}
