using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Codecs.Simpletext;
public sealed class SimpleTextKnnVectorsFormat : KnnVectorsFormat
{
    public SimpleTextKnnVectorsFormat() : base("SimpleTextKnnVectorsFormat")
    {
    }

    public override KnnVectorsWriter FieldsWriter(SegmentWriteState state)
    {
        return new SimpleTextKnnVectorsWriter(state);
    }

    public override KnnVectorsReader FieldsReader(SegmentReadState state)
    {
        return new SimpleTextKnnVectorsReader(state);
    }

    public override int GetMaxDimensions(string fieldName)
    {
        return KnnVectorsFormat.DEFAULT_MAX_DIMENSIONS;
    }

    /// <summary>
    /// Extension of vectors data file
    /// </summary>
    internal static readonly string VECTOR_EXTENSION = "vec";
    /// <summary>
    /// Extension of vectors index file
    /// </summary>
    internal static readonly string META_EXTENSION = "gri";
}