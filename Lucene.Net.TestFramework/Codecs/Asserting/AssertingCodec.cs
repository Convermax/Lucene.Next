using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Perfield;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Tests.Codecs.Asserting;
public class AssertingCodec : FilterCodec
{
    internal static void AssertThread(string @object, ThreadWrapper creationThread)
    {
        if (creationThread != Thread.CurrentThread())
        {
            throw new InvalidOperationException(@object + " are only supposed to be consumed in " + "the thread in which they have been acquired. But was acquired in " + creationThread + " and consumed in " + Thread.CurrentThread() + ".");
        }
    }

    private readonly PostingsFormat postings = new AnonymousPerFieldPostingsFormat();
    private sealed class AnonymousPerFieldPostingsFormat : PerFieldPostingsFormat
    {
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            return this.GetPostingsFormatForField(field);
        }
    }

    private readonly DocValuesFormat docValues = new AnonymousPerFieldDocValuesFormat();
    private sealed class AnonymousPerFieldDocValuesFormat : PerFieldDocValuesFormat
    {
        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            return this.GetDocValuesFormatForField(field);
        }
    }

    private readonly KnnVectorsFormat knnVectorsFormat = new AnonymousPerFieldKnnVectorsFormat();
    private sealed class AnonymousPerFieldKnnVectorsFormat : PerFieldKnnVectorsFormat
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return this.GetKnnVectorsFormatForField(field);
        }
    }

    private readonly TermVectorsFormat vectors = new AssertingTermVectorsFormat();
    private readonly StoredFieldsFormat storedFields = new AssertingStoredFieldsFormat();
    private readonly NormsFormat norms = new AssertingNormsFormat();
    private readonly LiveDocsFormat liveDocs = new AssertingLiveDocsFormat();
    private readonly PostingsFormat defaultFormat = new AssertingPostingsFormat();
    private readonly DocValuesFormat defaultDVFormat = new AssertingDocValuesFormat();
    private readonly PointsFormat pointsFormat = new AssertingPointsFormat();
    private readonly KnnVectorsFormat defaultKnnVectorsFormat = new AssertingKnnVectorsFormat();
    public AssertingCodec() : base("Asserting", TestUtil.GetDefaultCodec())
    {
    }

    public override PostingsFormat PostingsFormat()
    {
        return postings;
    }

    public override TermVectorsFormat TermVectorsFormat()
    {
        return vectors;
    }

    public override StoredFieldsFormat StoredFieldsFormat()
    {
        return storedFields;
    }

    public override DocValuesFormat DocValuesFormat()
    {
        return docValues;
    }

    public override NormsFormat NormsFormat()
    {
        return norms;
    }

    public override LiveDocsFormat LiveDocsFormat()
    {
        return liveDocs;
    }

    public override PointsFormat PointsFormat()
    {
        return pointsFormat;
    }

    public override KnnVectorsFormat KnnVectorsFormat()
    {
        return knnVectorsFormat;
    }

    public override string ToString()
    {
        return "Asserting(" + @delegate + ")";
    }

    /// <summary>
    /// Returns the postings format that should be used for writing new segments of <code>field</code>.
    /// 
    /// <p>The default implementation always returns "Asserting"
    /// </summary>
    public virtual PostingsFormat GetPostingsFormatForField(string field)
    {
        return defaultFormat;
    }

    /// <summary>
    /// Returns the docvalues format that should be used for writing new segments of <code>field</code>
    /// .
    /// 
    /// <p>The default implementation always returns "Asserting"
    /// </summary>
    public virtual DocValuesFormat GetDocValuesFormatForField(string field)
    {
        return defaultDVFormat;
    }

    /// <summary>
    /// Returns the vectors format that should be used for writing new segments of <code>field</code>.
    /// 
    /// <p>The default implementation always returns "Asserting"
    /// </summary>
    public virtual KnnVectorsFormat GetKnnVectorsFormatForField(string field)
    {
        return defaultKnnVectorsFormat;
    }
}