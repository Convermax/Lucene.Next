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
public sealed class SimpleTextPointsFormat : PointsFormat
{
    public override PointsWriter FieldsWriter(SegmentWriteState state)
    {
        return new SimpleTextPointsWriter(state);
    }

    public override PointsReader FieldsReader(SegmentReadState state)
    {
        return new SimpleTextPointsReader(state);
    }

    /// <summary>
    /// Extension of points data file
    /// </summary>
    internal static readonly string POINT_EXTENSION = "dim";
    /// <summary>
    /// Extension of points index file
    /// </summary>
    internal static readonly string POINT_INDEX_EXTENSION = "dii";
}