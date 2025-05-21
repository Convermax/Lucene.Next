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

namespace Org.Apache.Lucene.Codecs;
public abstract class FilterCodec : Codec
{
    /// <summary>
    /// The codec to filter.
    /// </summary>
    protected readonly Codec @delegate;
    /// <summary>
    /// Sole constructor. When subclassing this codec, create a no-arg ctor and pass the delegate codec
    /// and a unique name to this ctor.
    /// </summary>
    protected FilterCodec(string name, Codec @delegate) : base(name)
    {
        this.@delegate = @delegate;
    }

    public override DocValuesFormat DocValuesFormat()
    {
        return @delegate.DocValuesFormat();
    }

    public override FieldInfosFormat FieldInfosFormat()
    {
        return @delegate.FieldInfosFormat();
    }

    public override LiveDocsFormat LiveDocsFormat()
    {
        return @delegate.LiveDocsFormat();
    }

    public override NormsFormat NormsFormat()
    {
        return @delegate.NormsFormat();
    }

    public override PostingsFormat PostingsFormat()
    {
        return @delegate.PostingsFormat();
    }

    public override SegmentInfoFormat SegmentInfoFormat()
    {
        return @delegate.SegmentInfoFormat();
    }

    public override StoredFieldsFormat StoredFieldsFormat()
    {
        return @delegate.StoredFieldsFormat();
    }

    public override TermVectorsFormat TermVectorsFormat()
    {
        return @delegate.TermVectorsFormat();
    }

    public override CompoundFormat CompoundFormat()
    {
        return @delegate.CompoundFormat();
    }

    public override PointsFormat PointsFormat()
    {
        return @delegate.PointsFormat();
    }

    public override KnnVectorsFormat KnnVectorsFormat()
    {
        return @delegate.KnnVectorsFormat();
    }
}