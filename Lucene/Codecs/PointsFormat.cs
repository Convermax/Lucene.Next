using Lucene.Index;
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

namespace Lucene.Codecs;
public abstract class PointsFormat
{
    /// <summary>
    /// Creates a new point format.
    /// </summary>
    protected PointsFormat()
    {
    }

    /// <summary>
    /// Writes a new segment
    /// </summary>
    public abstract PointsWriter FieldsWriter(SegmentWriteState state);
    /// <summary>
    /// Reads a segment. NOTE: by the time this call returns, it must hold open any files it will need
    /// to use; else, those files may be deleted. Additionally, required files may be deleted during
    /// the execution of this call before there is a chance to open them. Under these circumstances an
    /// IOException should be thrown by the implementation. IOExceptions are expected and will
    /// automatically cause a retry of the segment opening logic with the newly revised segments.
    /// </summary>
    public abstract PointsReader FieldsReader(SegmentReadState state);
    /// <summary>
    /// A {@code PointsFormat} that has nothing indexed
    /// </summary>
    public static readonly PointsFormat EMPTY = new AnonymousPointsFormat();
    private sealed class AnonymousPointsReader : PointsReader
    {
        public override void Dispose()
        {
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override PointValues GetValues(string field)
        {
            throw new ArgumentException("field=\"" + field + "\" was not indexed with points");
        }
    }

    private sealed class AnonymousPointsFormat : PointsFormat
    {
        public override PointsWriter FieldsWriter(SegmentWriteState state)
        {
            throw new NotSupportedException();
        }

        public override PointsReader FieldsReader(SegmentReadState state)
        {
            return new AnonymousPointsReader();
        }
    }
}