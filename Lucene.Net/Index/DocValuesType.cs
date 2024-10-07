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

namespace Lucene.Index;
public enum DocValuesType
{
    /// <summary>
    /// No doc values for this field.
    /// </summary>
    NONE,
    /// <summary>
    /// A per-document Number
    /// </summary>
    NUMERIC,
    /// <summary>
    /// A per-document byte[]. Values may be larger than 32766 bytes, but different codecs may enforce
    /// their own limits.
    /// </summary>
    BINARY,
    /// <summary>
    /// A pre-sorted byte[]. Fields with this type only store distinct byte values and store an
    /// additional offset pointer per document to dereference the shared byte[]. The stored byte[] is
    /// presorted and allows access via document id, ordinal and by-value. Values must be {@code <  =  ///3 2 7 6 6 } bytes. 
    /// </summary>
    SORTED,
    /// <summary>
    /// A pre-sorted Number[]. Fields with this type store numeric values in sorted order according to
    /// {@link Long#compare(long, long)}.
    /// </summary>
    SORTED_NUMERIC,
    /// <summary>
    /// A pre-sorted Set&lt;byte[]&gt;. Fields with this type only store distinct byte values and store
    /// additional offset pointers per document to dereference the shared byte[]s. The stored byte[] is
    /// presorted and allows access via document id, ordinal and by-value. Values must be {@code <  =  ///3 2 7 6 6 } bytes. 
    /// </summary>
    SORTED_SET
// --------------------
// TODO enum body members
// // pkg-private for use in FieldInfo
// final boolean supportsSkipIndex;
// DocValuesType(boolean supportsSkipIndex) {
//     this.supportsSkipIndex = supportsSkipIndex;
// }
// --------------------
}

public static class DocValuesTypeUtils
{
    static Dictionary<DocValuesType, bool> IndexMap = new Dictionary<DocValuesType, bool>
    {
        { DocValuesType.NONE, false },
        { DocValuesType.NUMERIC, true },
        { DocValuesType.BINARY, false },
        { DocValuesType.SORTED, true },
        { DocValuesType.SORTED_NUMERIC, true },
        {  DocValuesType.SORTED_SET, true }
    };

    public static bool SupportsSkipIndex(this DocValuesType type)
    {
        return IndexMap[type];
    }
}