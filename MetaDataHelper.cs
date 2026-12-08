using System;
using System.Reflection.Metadata;

namespace fileDAGService;

internal static class MetaDataHelper
{
    public const uint MaxFileSize = (1u << 30) - 1;   // 1,073,741,823 bytes (~1 GiB)
    public const uint MaxTimestamp = uint.MaxValue;   // 4,294,967,295 s (up to Feb 7, 2106)

    public static uint ToRawTimestamp(DateTime value)
    {
        long seconds = (value.ToUniversalTime() - DateTime.UnixEpoch).Ticks / TimeSpan.TicksPerSecond;

        // Clamp: pre-1970 is 0, post-2106 is max
        return seconds <= 0 ? 0u : seconds >= uint.MaxValue ? uint.MaxValue : (uint)seconds;
    }
    
    public static DateTime FromRawTimestamp(uint raw)
    {
        return DateTimeOffset.FromUnixTimeSeconds(raw).UtcDateTime;
    }

}