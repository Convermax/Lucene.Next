using Lucene.Analysis;
using Lucene.Codecs;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Codecs.Asserting;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Search;
public class TestVectorSimilarityValuesSource : LuceneTestCase
{
    private static Lucene.Store.Directory dir;
    private static Analyzer analyzer;
    private static IndexReader reader;
    private static IndexSearcher searcher;
    public TestVectorSimilarityValuesSource()
    {
        dir = NewDirectory();
        analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwConfig = NewIndexWriterConfig(analyzer);
        iwConfig.SetCodec(new AnonymousAssertingCodec());
        iwConfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwConfig);
        Lucene.Document.Document document = new Lucene.Document.Document();
        document.Add(new StringField("id", "1", Field.Store.NO));
        document.Add(new SortedDocValuesField("id", new BytesRef("1")));
        document.Add(new KnnFloatVectorField("knnFloatField1", new float[] { 1.0F, 2.0F, 3.0F }));
        document.Add(new KnnFloatVectorField("knnFloatField2", new float[] { 2.2F, -3.2F, -3.1F }, VectorSimilarityFunction.DOT_PRODUCT));
        document.Add(new KnnFloatVectorField("knnFloatField3", new float[] { 4.5F, 10.3F, -7.0F }, VectorSimilarityFunction.COSINE));
        document.Add(new KnnFloatVectorField("knnFloatField4", new float[] { -1.3F, 1.0F, 1.0F }, VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT));
        document.Add(new KnnFloatVectorField("knnFloatField5", new float[] { -6.7F, -1.0F, -0.9F }));
        document.Add(new KnnByteVectorField("knnByteField1", new byte[] { 106, 80, 127 }));
        document.Add(new KnnByteVectorField("knnByteField2", new byte[] { 4, 2, 3 }, VectorSimilarityFunction.DOT_PRODUCT));
        document.Add(new KnnByteVectorField("knnByteField3", new byte[] { unchecked((byte)-121), unchecked((byte)-64), unchecked((byte)-1) }, VectorSimilarityFunction.COSINE));
        document.Add(new KnnByteVectorField("knnByteField4", new byte[] { unchecked((byte)-127), 127, 127 }, VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT));
        iw.AddDocument(document);
        Lucene.Document.Document document2 = new Lucene.Document.Document();
        document2.Add(new StringField("id", "2", Field.Store.NO));
        document2.Add(new SortedDocValuesField("id", new BytesRef("2")));
        document2.Add(new KnnFloatVectorField("knnFloatField1", new float[] { 1.0F, 2.0F, 3.0F }));
        document2.Add(new KnnFloatVectorField("knnFloatField2", new float[] { -5.2F, 8.7F, 3.1F }, VectorSimilarityFunction.DOT_PRODUCT));
        document2.Add(new KnnFloatVectorField("knnFloatField3", new float[] { 0.2F, -3.2F, 3.1F }, VectorSimilarityFunction.COSINE));
        document2.Add(new KnnFloatVectorField("knnFloatField5", new float[] { 2F, 13.2F, 9.1F }));
        document2.Add(new KnnByteVectorField("knnByteField1", new byte[] { 1, unchecked((byte)-2), unchecked((byte)-30) }));
        document2.Add(new KnnByteVectorField("knnByteField2", new byte[] { 40, 21, 3 }, VectorSimilarityFunction.DOT_PRODUCT));
        document2.Add(new KnnByteVectorField("knnByteField3", new byte[] { 9, 2, 3 }, VectorSimilarityFunction.COSINE));
        document2.Add(new KnnByteVectorField("knnByteField4", new byte[] { 14, 29, 31 }, VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT));
        iw.AddDocument(document2);
        Lucene.Document.Document document3 = new Lucene.Document.Document();
        document3.Add(new StringField("id", "3", Field.Store.NO));
        document3.Add(new SortedDocValuesField("id", new BytesRef("3")));
        document3.Add(new KnnFloatVectorField("knnFloatField1", new float[] { 1.0F, 2.0F, 3.0F }));
        document3.Add(new KnnFloatVectorField("knnFloatField2", new float[] { -8.0F, 7.0F, -6.0F }, VectorSimilarityFunction.DOT_PRODUCT));
        document3.Add(new KnnFloatVectorField("knnFloatField5", new float[] { 5.2F, 3.2F, 3.1F }));
        document3.Add(new KnnByteVectorField("knnByteField1", new byte[] { unchecked((byte)-128), 0, 127 }));
        document3.Add(new KnnByteVectorField("knnByteField2", new byte[] { unchecked((byte)-1), unchecked((byte)-2), unchecked((byte)-3) }, VectorSimilarityFunction.DOT_PRODUCT));
        document3.Add(new KnnByteVectorField("knnByteField3", new byte[] { 4, 2, 3 }, VectorSimilarityFunction.COSINE));
        document3.Add(new KnnByteVectorField("knnByteField4", new byte[] { unchecked((byte)-4), unchecked((byte)-2), unchecked((byte)-128) }, VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT));
        document3.Add(new KnnByteVectorField("knnByteField5", new byte[] { unchecked((byte)-120), unchecked((byte)-2), 3 }));
        iw.AddDocument(document3);
        iw.Commit();
        iw.ForceMerge(1);
        reader = iw.GetReader();
        searcher = NewSearcher(reader);
        iw.Dispose();
    }

    private sealed class AnonymousAssertingCodec : AssertingCodec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return TestUtil.GetDefaultKnnVectorsFormat();
        }
    }

    [AfterClass]
    public static void AfterClass()
    {
        base.Dispose();
        searcher = null;
        IOUtils.Dispose(reader, dir, analyzer);
    }

    public virtual void TestEuclideanSimilarityValuesSource()
    {
        float[] floatQueryVector = new float[]
        {
            9.0F,
            1.0F,
            -10.0F
        };
        // Checks the computed similarity score between indexed vectors and query vector
        // using DVS is correct by passing indexed and query vector in #compare
        DoubleValues dv = DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], floatQueryVector, "knnFloatField1");
        AssertTrue(dv.AdvanceExact(0) && dv.DoubleValue() == VectorSimilarityFunction.EUCLIDEAN.Compare(new float[] { 1.0F, 2.0F, 3.0F }, floatQueryVector));
        AssertTrue(dv.AdvanceExact(1) && dv.DoubleValue() == VectorSimilarityFunction.EUCLIDEAN.Compare(new float[] { 1.0F, 2.0F, 3.0F }, floatQueryVector));
        AssertTrue(dv.AdvanceExact(2) && dv.DoubleValue() == VectorSimilarityFunction.EUCLIDEAN.Compare(new float[] { 1.0F, 2.0F, 3.0F }, floatQueryVector));
        dv = DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], floatQueryVector, "knnFloatField5");
        AssertTrue(dv.AdvanceExact(0) && dv.DoubleValue() == VectorSimilarityFunction.EUCLIDEAN.Compare(new float[] { -6.7F, -1.0F, -0.9F }, floatQueryVector));
        AssertTrue(dv.AdvanceExact(1) && dv.DoubleValue() == VectorSimilarityFunction.EUCLIDEAN.Compare(new float[] { 2.0F, 13.2F, 9.1F }, floatQueryVector));
        AssertTrue(dv.AdvanceExact(2) && dv.DoubleValue() == VectorSimilarityFunction.EUCLIDEAN.Compare(new float[] { 5.2F, 3.2F, 3.1F }, floatQueryVector));
        byte[] byteQueryVector = new byte[]
        {
            unchecked((byte)-128),
            2,
            127
        };
        dv = DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], byteQueryVector, "knnByteField1");
        AssertTrue(dv.AdvanceExact(0) && dv.DoubleValue() == VectorSimilarityFunction.EUCLIDEAN.Compare(new byte[] { 106, 80, 127 }, byteQueryVector));
        AssertTrue(dv.AdvanceExact(1) && dv.DoubleValue() == VectorSimilarityFunction.EUCLIDEAN.Compare(new byte[] { 1, unchecked((byte)-2), unchecked((byte)-30) }, byteQueryVector));
        AssertTrue(dv.AdvanceExact(2) && dv.DoubleValue() == VectorSimilarityFunction.EUCLIDEAN.Compare(new byte[] { unchecked((byte)-128), 0, 127 }, byteQueryVector));
        dv = DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], byteQueryVector, "knnByteField5");
        AssertFalse(dv.AdvanceExact(0));
        AssertFalse(dv.AdvanceExact(1));
        AssertTrue(dv.AdvanceExact(2) && dv.DoubleValue() == VectorSimilarityFunction.EUCLIDEAN.Compare(new byte[] { unchecked((byte)-120), unchecked((byte)-2), 3 }, byteQueryVector));
    }

    public virtual void TestDotSimilarityValuesSource()
    {
        float[] floatQueryVector = new float[]
        {
            10.0F,
            1.0F,
            -8.5F
        };
        // Checks the computed similarity score between indexed vectors and query vector
        // using DVS is correct by passing indexed and query vector in #compare
        DoubleValues dv = DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], floatQueryVector, "knnFloatField2");
        AssertTrue(dv.AdvanceExact(0) && dv.DoubleValue() == VectorSimilarityFunction.DOT_PRODUCT.Compare(new float[] { 2.2F, -3.2F, -3.1F }, floatQueryVector));
        AssertTrue(dv.AdvanceExact(1) && dv.DoubleValue() == VectorSimilarityFunction.DOT_PRODUCT.Compare(new float[] { -5.2F, 8.7F, 3.1F }, floatQueryVector));
        AssertTrue(dv.AdvanceExact(2) && dv.DoubleValue() == VectorSimilarityFunction.DOT_PRODUCT.Compare(new float[] { -8.0F, 7.0F, -6.0F }, floatQueryVector));
        byte[] byteQueryVector = new byte[]
        {
            unchecked((byte)-128),
            2,
            127
        };
        dv = DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], byteQueryVector, "knnByteField2");
        AssertTrue(dv.AdvanceExact(0) && dv.DoubleValue() == VectorSimilarityFunction.DOT_PRODUCT.Compare(new byte[] { 4, 2, 3 }, byteQueryVector));
        AssertTrue(dv.AdvanceExact(1) && dv.DoubleValue() == VectorSimilarityFunction.DOT_PRODUCT.Compare(new byte[] { 40, 21, 3 }, byteQueryVector));
        AssertTrue(dv.AdvanceExact(2) && dv.DoubleValue() == VectorSimilarityFunction.DOT_PRODUCT.Compare(new byte[] { unchecked((byte)-1), unchecked((byte)-2), unchecked((byte)-3) }, byteQueryVector));
    }

    public virtual void TestCosineSimilarityValuesSource()
    {
        float[] floatQueryVector = new float[]
        {
            0.6F,
            -1.6F,
            38.0F
        };
        // Checks the computed similarity score between indexed vectors and query vector
        // using DVS is correct by passing indexed and query vector in #compare
        DoubleValues dv = DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], floatQueryVector, "knnFloatField3");
        AssertTrue(dv.AdvanceExact(0) && dv.DoubleValue() == VectorSimilarityFunction.COSINE.Compare(new float[] { 4.5F, 10.3F, -7.0F }, floatQueryVector));
        AssertTrue(dv.AdvanceExact(1) && dv.DoubleValue() == VectorSimilarityFunction.COSINE.Compare(new float[] { 0.2F, -3.2F, 3.1F }, floatQueryVector));
        AssertFalse(dv.AdvanceExact(2));
        byte[] byteQueryVector = new byte[]
        {
            unchecked((byte)-10),
            8,
            0
        };
        dv = DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], byteQueryVector, "knnByteField3");
        AssertTrue(dv.AdvanceExact(0) && dv.DoubleValue() == VectorSimilarityFunction.COSINE.Compare(new byte[] { unchecked((byte)-121), unchecked((byte)-64), unchecked((byte)-1) }, byteQueryVector));
        AssertTrue(dv.AdvanceExact(1) && dv.DoubleValue() == VectorSimilarityFunction.COSINE.Compare(new byte[] { 9, 2, 3 }, byteQueryVector));
        AssertTrue(dv.AdvanceExact(2) && dv.DoubleValue() == VectorSimilarityFunction.COSINE.Compare(new byte[] { 4, 2, 3 }, byteQueryVector));
    }

    public virtual void TestMaximumProductSimilarityValuesSource()
    {
        float[] floatQueryVector = new float[]
        {
            1.0F,
            -6.0F,
            -10.0F
        };
        // Checks the computed similarity score between indexed vectors and query vector
        // using DVS is correct by passing indexed and query vector in #compare
        DoubleValues dv = DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], floatQueryVector, "knnFloatField4");
        AssertTrue(dv.AdvanceExact(0));
        AssertEquals(VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT.Compare(new float[] { -1.3F, 1.0F, 1.0F }, floatQueryVector), dv.DoubleValue(), 0.0001);
        AssertFalse(dv.AdvanceExact(1));
        AssertFalse(dv.AdvanceExact(2));
        byte[] byteQueryVector = new byte[]
        {
            unchecked((byte)-127),
            127,
            127
        };
        dv = DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], byteQueryVector, "knnByteField4");
        AssertTrue(dv.AdvanceExact(0));
        AssertEquals(VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT.Compare(new byte[] { unchecked((byte)-127), 127, 127 }, byteQueryVector), dv.DoubleValue(), 0.0001);
        AssertTrue(dv.AdvanceExact(1));
        AssertEquals(VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT.Compare(new byte[] { 14, 29, 31 }, byteQueryVector), dv.DoubleValue(), 0.0001);
        AssertTrue(dv.AdvanceExact(2));
        AssertEquals(VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT.Compare(new byte[] { unchecked((byte)-4), unchecked((byte)-2), unchecked((byte)-128) }, byteQueryVector), dv.DoubleValue(), 0.0001);
    }

    public virtual void TestFailuresWithSimilarityValuesSource()
    {
        float[] floatQueryVector = new float[]
        {
            1.1F,
            2.2F,
            3.3F
        };
        byte[] byteQueryVector = new byte[]
        {
            unchecked((byte)-10),
            20,
            30
        };
        ExpectThrows(typeof(InvalidOperationException), (() => DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], floatQueryVector, "knnByteField1")));
        ExpectThrows(typeof(InvalidOperationException), (() => DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], byteQueryVector, "knnFloatField1")));
        DoubleValues dv = DoubleValuesSource.SimilarityToQueryVector(searcher.reader.Leaves()[0], floatQueryVector, "knnFloatField1");
        AssertTrue(dv.AdvanceExact(0));
        AssertEquals(dv.DoubleValue(), VectorSimilarityFunction.EUCLIDEAN.Compare(new float[] { 1.0F, 2.0F, 3.0F }, floatQueryVector), 0.0);
        AssertNotEquals(dv.DoubleValue(), VectorSimilarityFunction.DOT_PRODUCT.Compare(new float[] { 1.0F, 2.0F, 3.0F }, floatQueryVector));
        AssertNotEquals(dv.DoubleValue(), VectorSimilarityFunction.COSINE.Compare(new float[] { 1.0F, 2.0F, 3.0F }, floatQueryVector));
        AssertNotEquals(dv.DoubleValue(), VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT.Compare(new float[] { 1.0F, 2.0F, 3.0F }, floatQueryVector));
    }
}