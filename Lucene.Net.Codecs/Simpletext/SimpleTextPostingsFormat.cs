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
internal sealed class SimpleTextPostingsFormat : PostingsFormat
{
    public SimpleTextPostingsFormat() : base("SimpleText")
    {
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        return new SimpleTextFieldsWriter(state);
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        return new SimpleTextFieldsReader(state);
    }

    /// <summary>
    /// Extension of freq postings file
    /// </summary>
    internal static readonly string POSTINGS_EXTENSION = "pst";
    internal static string GetPostingsFileName(string segment, string segmentSuffix)
    {
        return IndexFileNames.SegmentFileName(segment, segmentSuffix, POSTINGS_EXTENSION);
    }
}