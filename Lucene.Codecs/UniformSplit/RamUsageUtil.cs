using Lucene.Index;
using Lucene.Util;
using static Lucene.Util.RamUsageEstimator;

namespace Lucene.Codecs.UniformSplit;

/// <summary>
/// Utility methods to estimate the RAM usage of objects. It relies on <see cref="RamUsageEstimator"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class RamUsageUtil
{
    private static readonly long BytesRefBaseRamUsage = ShallowSizeOfInstance(typeof(BytesRef));
    private static readonly long BytesRefBuilderBaseRamUsage = ShallowSizeOfInstance(typeof(BytesRefBuilder));
    private static readonly long HashMapBaseRamUsage = RamUsageEstimator.ShallowSizeOfInstance(typeof(Dictionary<object, object>));
    private static readonly long HashMapEntryBaseRamUsage;
    private static readonly long UnmodifiableArrayListBaseRamUsage;
    static RamUsageUtil()
    {
        Dictionary<object, object> map = new Dictionary<object, object>();
        map.Put(map, map);
        HashMapEntryBaseRamUsage = RamUsageEstimator.ShallowSizeOf(map.EntrySet().GetEnumerator().Next());
        UnmodifiableArrayListBaseRamUsage = RamUsageEstimator.ShallowSizeOf(Collections.UnmodifiableList(new List<object>())) + RamUsageEstimator.ShallowSizeOfInstance(typeof(List<object>));
    }

    public static long RamBytesUsed(BytesRef bytesRef)
    {
        return BytesRefBaseRamUsage + RamUsageEstimator.SizeOf(bytesRef.bytes);
    }

    public static long RamBytesUsed(BytesRefBuilder bytesRefBuilder)
    {
        return BytesRefBuilderBaseRamUsage + RamBytesUsed(bytesRefBuilder.Get());
    }

    public static long RamBytesUsed(TermState termState)
    {
        return DeltaBaseTermStateSerializer.RamBytesUsed(termState);
    }

    public static long RamBytesUsedByByteArrayOfLength(int length)
    {
        return AlignObjectSize((long)NumBytesArrayHeader + (long)sizeof(byte) * length);
    }

    public static long RamBytesUsedByHashMapOfSize(int size)
    {
        return HashMapBaseRamUsage + RamUsageUtil.RamBytesUsedByObjectArrayOfLength((int)(size / 0.6)) + HashMapEntryBaseRamUsage * size;
    }

    public static long RamBytesUsedByUnmodifiableArrayListOfSize(int size)
    {
        return UnmodifiableArrayListBaseRamUsage + RamBytesUsedByObjectArrayOfLength(size);
    }

    public static long RamBytesUsedByObjectArrayOfLength(int length)
    {
        return AlignObjectSize((long)NumBytesArrayHeader + (long)NumBytesObjectRef * length);
    }
}
