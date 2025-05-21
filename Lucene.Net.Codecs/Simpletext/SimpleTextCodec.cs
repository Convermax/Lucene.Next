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

namespace Org.Apache.Lucene.Codecs.Simpletext;
public sealed class SimpleTextCodec : Codec
{
    private readonly PostingsFormat postings = new SimpleTextPostingsFormat();
    private readonly StoredFieldsFormat storedFields = new SimpleTextStoredFieldsFormat();
    private readonly SegmentInfoFormat segmentInfos = new SimpleTextSegmentInfoFormat();
    private readonly FieldInfosFormat fieldInfosFormat = new SimpleTextFieldInfosFormat();
    private readonly TermVectorsFormat vectorsFormat = new SimpleTextTermVectorsFormat();
    private readonly NormsFormat normsFormat = new SimpleTextNormsFormat();
    private readonly LiveDocsFormat liveDocs = new SimpleTextLiveDocsFormat();
    private readonly DocValuesFormat dvFormat = new SimpleTextDocValuesFormat();
    private readonly CompoundFormat compoundFormat = new SimpleTextCompoundFormat();
    private readonly PointsFormat pointsFormat = new SimpleTextPointsFormat();
    private readonly KnnVectorsFormat knnVectorsFormat = new SimpleTextKnnVectorsFormat();
    public SimpleTextCodec() : base("SimpleText")
    {
    }

    public override PostingsFormat PostingsFormat()
    {
        return postings;
    }

    public override StoredFieldsFormat StoredFieldsFormat()
    {
        return storedFields;
    }

    public override TermVectorsFormat TermVectorsFormat()
    {
        return vectorsFormat;
    }

    public override FieldInfosFormat FieldInfosFormat()
    {
        return fieldInfosFormat;
    }

    public override SegmentInfoFormat SegmentInfoFormat()
    {
        return segmentInfos;
    }

    public override NormsFormat NormsFormat()
    {
        return normsFormat;
    }

    public override LiveDocsFormat LiveDocsFormat()
    {
        return liveDocs;
    }

    public override DocValuesFormat DocValuesFormat()
    {
        return dvFormat;
    }

    public override CompoundFormat CompoundFormat()
    {
        return compoundFormat;
    }

    public override PointsFormat PointsFormat()
    {
        return pointsFormat;
    }

    public override KnnVectorsFormat KnnVectorsFormat()
    {
        return knnVectorsFormat;
    }
}