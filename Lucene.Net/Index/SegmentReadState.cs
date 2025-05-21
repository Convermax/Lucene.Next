using Org.Apache.Lucene.Codecs;
// javadocs
using Org.Apache.Lucene.Codecs.Perfield;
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

namespace Org.Apache.Lucene.Index;
public class SegmentReadState
{
    /// <summary>
    /// {@link Directory} where this segment is read from.
    /// </summary>
    public readonly Org.Apache.Lucene.Store.Directory directory;
    /// <summary>
    /// {@link SegmentInfo} describing this segment.
    /// </summary>
    public readonly Org.Apache.Lucene.Index.SegmentInfo segmentInfo;
    /// <summary>
    /// {@link FieldInfos} describing all fields in this segment.
    /// </summary>
    public readonly FieldInfos fieldInfos;
    /// <summary>
    /// {@link IOContext} to pass to {@link Directory#openInput(String,IOContext)}.
    /// </summary>
    public readonly Org.Apache.Lucene.Store.IOContext context;
    /// <summary>
    /// Unique suffix for any postings files read for this segment. {@link PerFieldPostingsFormat} sets
    /// this for each of the postings formats it wraps. If you create a new {@link PostingsFormat} then
    /// any files you write/read must be derived using this suffix (use {@link
    /// IndexFileNames#segmentFileName(String,String,String)}).
    /// </summary>
    public readonly string segmentSuffix;
    /// <summary>
    /// Create a {@code SegmentReadState}.
    /// </summary>
    public SegmentReadState(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.SegmentInfo info, FieldInfos fieldInfos, Org.Apache.Lucene.Store.IOContext context) : this(dir, info, fieldInfos, context, "")
    {
    }

    /// <summary>
    /// Create a {@code SegmentReadState}.
    /// </summary>
    public SegmentReadState(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.SegmentInfo info, FieldInfos fieldInfos, Org.Apache.Lucene.Store.IOContext context, string segmentSuffix)
    {
        this.directory = dir;
        this.segmentInfo = info;
        this.fieldInfos = fieldInfos;
        this.context = context;
        this.segmentSuffix = segmentSuffix;
    }

    /// <summary>
    /// Create a {@code SegmentReadState}.
    /// </summary>
    public SegmentReadState(SegmentReadState other, string newSegmentSuffix)
    {
        this.directory = other.directory;
        this.segmentInfo = other.segmentInfo;
        this.fieldInfos = other.fieldInfos;
        this.context = other.context;
        this.segmentSuffix = newSegmentSuffix;
    }
}