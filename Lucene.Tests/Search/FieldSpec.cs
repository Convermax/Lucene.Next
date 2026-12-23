using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Search;
/// <summary>
/// Shared schema description used by {@link RandomIndexBuilder} (write side) and {@link
/// RandomLuceneQueryGenerator} (query side).
/// </summary>
internal record FieldSpec(string name, FieldSpec.FieldKind kind, IList<BytesRef> terms, long minValue, long maxValue)
{
    internal enum FieldKind
    {
        INDEXED_KEYWORD, DV_KEYWORD, DV_NUMERIC, POINT_LONG,
    }

    internal static FieldSpec Keyword(string name, FieldKind kind, IList<BytesRef> terms)
    {
        return new FieldSpec(name, kind, terms, 0, 0);
    }

    internal static FieldSpec Numeric(string name, FieldKind kind, long minValue, long maxValue)
    {
        return new FieldSpec(name, kind, Array.Empty<BytesRef>(), minValue, maxValue);
    }
}
