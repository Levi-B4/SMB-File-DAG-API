using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.AspNetCore.SignalR;

namespace fileDAGService;

[StructLayout(LayoutKind.Sequential, Size = 4)]
internal readonly struct FileID
{
    private const uint CategoryMask = 0x1Fu;
    private const uint IndexMask = 0xFF_FFFFu;
    private const int IndexShift = 5;

    // [0] Category(5), [5] LocalID(24), [29] Reserved(3)
    private readonly uint fileID;
    public FileID(int category, int index)
    {
        if ((uint)category > CategoryMask)
            throw new ArgumentOutOfRangeException(nameof(category));

        if ((uint)index > IndexMask)
            throw new ArgumentOutOfRangeException(nameof(index));

        fileID = (uint)category | ((uint)index << IndexShift);
    }
    
    internal ushort Category => (ushort)(fileID & CategoryMask);

    internal int Index => (int)((fileID >> IndexShift) & IndexMask);
    
}