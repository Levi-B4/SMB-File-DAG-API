using System;
using System.IO;
using System.Runtime.InteropServices;

namespace fileDAGService;

[StructLayout(LayoutKind.Sequential, Pack = 1, Size = FileMetaData.TotalByteSize)]
internal struct FileMetaData
{
    public const int TotalByteSize = 8;
    private const uint FileSizeMask = 0b00_1111111111_1111111111_1111111111;
    private const uint ReservedMetaMask = ~FileSizeMask;

    private uint meta = 0;      // [0] Reserved(2), [2] FileSize(30) 
    // last changed timestamp dated using seconds since epoch
    private uint timestamp = 0; // [0] timestampMiddle(32)

    public FileMetaData(FileInfo file)
    {
        ArgumentNullException.ThrowIfNull(file);

        if (file.Length < 0 || file.Length > MetaDataHelper.MaxFileSize)
            throw new ArgumentOutOfRangeException(nameof(file), $"File size ({file.Length} bytes) cannot exceed {MetaDataHelper.MaxFileSize} bytes.");

        FileSize = (uint)file.Length;
        Timestamp = file.LastWriteTimeUtc;
    }

    public uint FileSize
    {
        readonly get => meta & FileSizeMask;
        set
        {
            if (value > MetaDataHelper.MaxFileSize)
                throw new ArgumentOutOfRangeException(nameof(value), $"File size cannot exceed {MetaDataHelper.MaxFileSize} bytes.");

            meta = (meta & ReservedMetaMask) | (value & FileSizeMask);
        }
    }

    public DateTime Timestamp
    {
        readonly get => MetaDataHelper.FromRawTimestamp(timestamp);
        set => timestamp = MetaDataHelper.ToRawTimestamp(value);
    }
}
