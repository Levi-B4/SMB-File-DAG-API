using System.Runtime.InteropServices;

namespace fileDAGService;

[StructLayout(LayoutKind.Sequential, Size = 4)]
internal struct FileID
{
    private uint fileID; // [0] Category(5), [5] LocalID(24), [29] Reserved(3)


}