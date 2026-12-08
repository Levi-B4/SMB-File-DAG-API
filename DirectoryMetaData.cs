using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace fileDAGService;

[StructLayout(LayoutKind.Sequential, Pack = 1, Size = DirectoryMetaData.TotalByteSize)]
internal struct DirectoryMetaData
{
    public const int TotalByteSize = 4;
    // last changed timestamp dated using seconds since epoch
    private uint timestamp = 0;

    public DirectoryMetaData(DirectoryInfo directory)
    {
        ArgumentNullException.ThrowIfNull(directory);

        this = default;
        Timestamp = directory.LastWriteTimeUtc;
    }

    public DateTime Timestamp
    {
        readonly get => MetaDataHelper.FromRawTimestamp(timestamp);
        set => timestamp = MetaDataHelper.ToRawTimestamp(value);
    }
}