using Org.Apache.Lucene.Codecs;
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

namespace Org.Apache.Lucene.Tests.Codecs.Cranky;
public class CrankyCodec : FilterCodec
{
    internal readonly Random random;
    /// <summary>
    /// Wrap the provided codec with crankiness. Try passing Asserting for the most fun.
    /// </summary>
    public CrankyCodec(Codec @delegate, Random random) : base(@delegate.GetName(), @delegate)
    {
        this.random = random;
    }

    public override DocValuesFormat DocValuesFormat()
    {
        return new CrankyDocValuesFormat(@delegate.DocValuesFormat(), random);
    }

    public override FieldInfosFormat FieldInfosFormat()
    {
        return new CrankyFieldInfosFormat(@delegate.FieldInfosFormat(), random);
    }

    public override LiveDocsFormat LiveDocsFormat()
    {
        return new CrankyLiveDocsFormat(@delegate.LiveDocsFormat(), random);
    }

    public override NormsFormat NormsFormat()
    {
        return new CrankyNormsFormat(@delegate.NormsFormat(), random);
    }

    public override PostingsFormat PostingsFormat()
    {
        return new CrankyPostingsFormat(@delegate.PostingsFormat(), random);
    }

    public override SegmentInfoFormat SegmentInfoFormat()
    {
        return new CrankySegmentInfoFormat(@delegate.SegmentInfoFormat(), random);
    }

    public override StoredFieldsFormat StoredFieldsFormat()
    {
        return new CrankyStoredFieldsFormat(@delegate.StoredFieldsFormat(), random);
    }

    public override TermVectorsFormat TermVectorsFormat()
    {
        return new CrankyTermVectorsFormat(@delegate.TermVectorsFormat(), random);
    }

    public override CompoundFormat CompoundFormat()
    {
        return new CrankyCompoundFormat(@delegate.CompoundFormat(), random);
    }

    public override PointsFormat PointsFormat()
    {
        return new CrankyPointsFormat(@delegate.PointsFormat(), random);
    }

    public override string ToString()
    {
        return "Cranky(" + @delegate + ")";
    }
}