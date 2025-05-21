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

namespace Org.Apache.Lucene.Codecs.Hnsw;
public abstract class FlatVectorsFormat : KnnVectorsFormat
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected FlatVectorsFormat(string name) : base(name)
    {
    }

    /// <summary>
    /// Returns a {@link FlatVectorsWriter} to write the vectors to the index.
    /// </summary>
    public abstract override FlatVectorsWriter FieldsWriter(SegmentWriteState state);
    /// <summary>
    /// Returns a {@link KnnVectorsReader} to read the vectors from the index.
    /// </summary>
    public abstract override FlatVectorsReader FieldsReader(SegmentReadState state);
    public override int GetMaxDimensions(string fieldName)
    {
        return 1024;
    }
}