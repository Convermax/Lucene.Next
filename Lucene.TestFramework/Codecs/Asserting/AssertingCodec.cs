using Lucene.Codecs;
using Lucene.Codecs.Perfield;
using Lucene.Tests.Util;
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

namespace Lucene.Tests.Codecs.Asserting;
public class AssertingCodec : FilterCodec
{
    /// <summary>
    /// Enum representing asserting format types that can be suppressed.
    /// </summary>
    public enum Format
    {
        POSTINGS,
        STORED_FIELDS,
        TERM_VECTORS,
        DOC_VALUES,
        NORMS,
        LIVE_DOCS,
        POINTS,
        KNN_VECTORS
    }

    private readonly EnumSet<Format> suppressedFormats;
    private bool IsSuppressed(Format format)
    {
        return suppressedFormats.Contains(format);
    }

    internal static void AssertThread(string @object, ThreadWrapper creationThread)
    {
        if (creationThread != Thread.CurrentThread)
        {
            throw new InvalidOperationException(@object + " are only supposed to be consumed in " + "the thread in which they have been acquired. But was acquired in " + creationThread + " and consumed in " + Thread.CurrentThread + ".");
        }
    }

    private readonly PostingsFormat postings ;
    private sealed class AnonymousPerFieldPostingsFormat : PerFieldPostingsFormat
    {
        public AnonymousPerFieldPostingsFormat(AssertingCodec pclass)
        {
            this.pclass = pclass;
        }
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            return this.pclass.GetPostingsFormatForField(field);
        }
        private readonly AssertingCodec pclass;
    }

    private readonly DocValuesFormat docValues ;
    private sealed class AnonymousPerFieldDocValuesFormat : PerFieldDocValuesFormat
    {
        public AnonymousPerFieldDocValuesFormat(AssertingCodec pclass)
        {
            this.pclass = pclass;
        }
        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            return this.pclass.GetDocValuesFormatForField(field);
        }
        private readonly AssertingCodec pclass;
    }

    private readonly KnnVectorsFormat knnVectorsFormat;
    private sealed class AnonymousPerFieldKnnVectorsFormat : PerFieldKnnVectorsFormat
    {
        public AnonymousPerFieldKnnVectorsFormat(AssertingCodec pclass)
        {
            this.pclass = pclass;
        }
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return this.pclass.GetKnnVectorsFormatForField(field);
        }
        private readonly AssertingCodec pclass;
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
        postings = new AnonymousPerFieldPostingsFormat(this);
        docValues = new AnonymousPerFieldDocValuesFormat(this);
        knnVectorsFormat = new AnonymousPerFieldKnnVectorsFormat(this);
        var suppressedFormats = EnumSet<AssertingCodec.Format>.NoneOf(typeof(AssertingCodec.Format));
        Type targetClass;
        try
        {
            targetClass = RandomizedContext.Current().GetTargetClass();
        }
        catch (InvalidOperationException _)
        {
            // Not under any randomized context.
            targetClass = null;
        }

        LuceneTestCase.SuppressAssertingFormatsAttribute suppressions;
        if (targetClass != null && (suppressions = targetClass.GetAnnotation<LuceneTestCase.SuppressAssertingFormatsAttribute>(typeof(LuceneTestCase.SuppressAssertingFormatsAttribute))) != null)
        {
            suppressedFormats.AddAll(DummyArrays.AsList(suppressions.value));
        }

        this.suppressedFormats = suppressedFormats;
    }

    public override PostingsFormat PostingsFormat()
    {
        return IsSuppressed(Format.POSTINGS) ? @delegate.PostingsFormat() : postings;
    }

    public override TermVectorsFormat TermVectorsFormat()
    {
        return IsSuppressed(Format.TERM_VECTORS) ? @delegate.TermVectorsFormat() : vectors;
    }

    public override StoredFieldsFormat StoredFieldsFormat()
    {
        return IsSuppressed(Format.STORED_FIELDS) ? @delegate.StoredFieldsFormat() : storedFields;
    }

    public override DocValuesFormat DocValuesFormat()
    {
        return IsSuppressed(Format.DOC_VALUES) ? @delegate.DocValuesFormat() : docValues;
    }

    public override NormsFormat NormsFormat()
    {
        return IsSuppressed(Format.NORMS) ? @delegate.NormsFormat() : norms;
    }

    public override LiveDocsFormat LiveDocsFormat()
    {
        return IsSuppressed(Format.LIVE_DOCS) ? @delegate.LiveDocsFormat() : liveDocs;
    }

    public override PointsFormat PointsFormat()
    {
        return IsSuppressed(Format.POINTS) ? @delegate.PointsFormat() : pointsFormat;
    }

    public override KnnVectorsFormat KnnVectorsFormat()
    {
        return IsSuppressed(Format.KNN_VECTORS) ? @delegate.KnnVectorsFormat() : knnVectorsFormat;
    }

    public override string ToString()
    {
        return "Asserting(" + @delegate + (suppressedFormats.IsEmpty() ? "" : ", suppressed: " + string.Join(", ", suppressedFormats.Select(f => f.ToString()))) + ")";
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