using System.Runtime.InteropServices;

namespace fileDAGService;

[StructLayout(LayoutKind.Sequential4)]
internal struct FileID
{
    private readonly uint fileID; // [0] Category(5), [5] LocalID(24), [29] Reserved(3)

    ushort GetCategory(){}
    int GetIndex(){}

    FileID(int category, int index)
}
