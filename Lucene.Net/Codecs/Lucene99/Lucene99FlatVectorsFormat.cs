using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Codecs.Lucene90;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Codecs.Lucene99;
public sealed class Lucene99FlatVectorsFormat : FlatVectorsFormat
{
    internal static readonly string NAME = "Lucene99FlatVectorsFormat";
    internal static readonly string META_CODEC_NAME = "Lucene99FlatVectorsFormatMeta";
    internal static readonly string VECTOR_DATA_CODEC_NAME = "Lucene99FlatVectorsFormatData";
    internal static readonly string META_EXTENSION = "vemf";
    internal static readonly string VECTOR_DATA_EXTENSION = "vec";
    public static readonly int VERSION_START = 0;
    public static readonly int VERSION_CURRENT = VERSION_START;
    internal static readonly int DIRECT_MONOTONIC_BLOCK_SHIFT = 16;
    private readonly FlatVectorsScorer vectorsScorer;
    /// <summary>
    /// Constructs a format
    /// </summary>
    public Lucene99FlatVectorsFormat(FlatVectorsScorer vectorsScorer) : base(NAME)
    {
        this.vectorsScorer = vectorsScorer;
    }

    public override FlatVectorsWriter FieldsWriter(SegmentWriteState state)
    {
        return new Lucene99FlatVectorsWriter(state, vectorsScorer);
    }

    public override FlatVectorsReader FieldsReader(SegmentReadState state)
    {
        return new Lucene99FlatVectorsReader(state, vectorsScorer);
    }

    public string ToString()
    {
        return "Lucene99FlatVectorsFormat(" + "vectorsScorer=" + vectorsScorer + ')';
    }
}