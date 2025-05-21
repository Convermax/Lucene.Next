using static Org.Apache.Lucene.Util.RamUsageEstimator;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Uniformsplit;
public class RamUsageUtil
{
    private static readonly long BYTES_REF_BASE_RAM_USAGE = ShallowSizeOfInstance(typeof(BytesRef));
    private static readonly long BYTES_REF_BUILDER_BASE_RAM_USAGE = ShallowSizeOfInstance(typeof(BytesRefBuilder));
    private static readonly long HASH_MAP_BASE_RAM_USAGE = RamUsageEstimator.ShallowSizeOfInstance(typeof(Dictionary));
    private static readonly long HASH_MAP_ENTRY_BASE_RAM_USAGE;
    private static readonly long UNMODIFIABLE_ARRAY_LIST_BASE_RAM_USAGE;
    static RamUsageUtil()
    {
        Dictionary<object, object> map = new Dictionary();
        map.Put(map, map);
        HASH_MAP_ENTRY_BASE_RAM_USAGE = RamUsageEstimator.ShallowSizeOf(map.EntrySet().GetEnumerator().Next());
        UNMODIFIABLE_ARRAY_LIST_BASE_RAM_USAGE = RamUsageEstimator.ShallowSizeOf(Collections.UnmodifiableList(new List())) + RamUsageEstimator.ShallowSizeOfInstance(typeof(List));
    }

    public static long RamBytesUsed(BytesRef bytesRef)
    {
        return BYTES_REF_BASE_RAM_USAGE + RamUsageEstimator.SizeOf(bytesRef.bytes);
    }

    public static long RamBytesUsed(BytesRefBuilder bytesRefBuilder)
    {
        return BYTES_REF_BUILDER_BASE_RAM_USAGE + RamBytesUsed(bytesRefBuilder.Get());
    }

    public static long RamBytesUsed(TermState termState)
    {
        return DeltaBaseTermStateSerializer.RamBytesUsed(termState);
    }

    public static long RamBytesUsedByByteArrayOfLength(int length)
    {
        return AlignObjectSize((long)(NUM_BYTES_ARRAY_HEADER) + (long)(sizeof(byte)) * length);
    }

    public static long RamBytesUsedByHashMapOfSize(int size)
    {
        return HASH_MAP_BASE_RAM_USAGE + RamUsageUtil.RamBytesUsedByObjectArrayOfLength((int)((size / 0.6))) + HASH_MAP_ENTRY_BASE_RAM_USAGE * size;
    }

    public static long RamBytesUsedByUnmodifiableArrayListOfSize(int size)
    {
        return UNMODIFIABLE_ARRAY_LIST_BASE_RAM_USAGE + RamBytesUsedByObjectArrayOfLength(size);
    }

    public static long RamBytesUsedByObjectArrayOfLength(int length)
    {
        return AlignObjectSize((long)(NUM_BYTES_ARRAY_HEADER) + (long)(NUM_BYTES_OBJECT_REF) * length);
    }
}