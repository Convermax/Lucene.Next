using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene100;
using Org.Apache.Lucene.Codecs.Perfield;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Quantization;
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

namespace Org.Apache.Lucene.Codecs.Lucene99;
public class TestLucene99ScalarQuantizedVectorsFormat : BaseKnnVectorsFormatTestCase
{
    internal KnnVectorsFormat format;
    internal float confidenceInterval;
    internal int bits;
    public override void SetUp()
    {
        bits = Random().NextBoolean() ? 4 : 7;
        confidenceInterval = Random().NextBoolean() ? Random().NextFloat(0.90F, 1.0F) : null;
        if (Random().NextBoolean())
        {
            confidenceInterval = 0F;
        }

        format = new Lucene99ScalarQuantizedVectorsFormat(confidenceInterval, bits, bits == 4 ? Random().NextBoolean() : false);
        base.SetUp();
    }

    protected override Codec GetCodec()
    {
        return new AnonymousLucene100Codec(this);
    }

    private sealed class AnonymousLucene100Codec : Lucene100Codec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return this.pclass.format;
        }

        private readonly TestLucene99ScalarQuantizedVectorsFormat pclass;
        public AnonymousLucene100Codec(TestLucene99ScalarQuantizedVectorsFormat pclass)
        {
            this.pclass = pclass;
        }
    }

    public virtual void TestSearch()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            // randomly reuse a vector, this ensures the underlying codec doesn't rely on the array
            // reference
            doc.Add(new KnnFloatVectorField("f", new float[] { 0, 1 }, VectorSimilarityFunction.DOT_PRODUCT));
            w.AddDocument(doc);
            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                if (r is CodecReader codecReader)
                {
                    KnnVectorsReader knnVectorsReader = codecReader.GetVectorReader();
                    // if this search found any results it would raise NPE attempting to collect them in our
                    // null collector
                    knnVectorsReader.Search("f", new float[] { 1, 0 }, null, null);
                }
                else
                {
                    Fail("reader is not CodecReader");
                }
            }
        }
    }

    public virtual void TestQuantizedVectorsWriteAndRead()
    {
        // create lucene directory with codec
        int numVectors = 1 + Random().NextInt(50);
        VectorSimilarityFunction similarityFunction = RandomSimilarity();
        bool normalize = similarityFunction == VectorSimilarityFunction.COSINE;
        int dim = Random().NextInt(64) + 1;
        if (dim % 2 == 1)
        {
            dim++;
        }

        IList<float[]> vectors = new List(numVectors);
        for (int i = 0; i < numVectors; i++)
        {
            vectors.Add(RandomVector(dim));
        }

        ScalarQuantizer scalarQuantizer = Lucene99ScalarQuantizedVectorsWriter.BuildScalarQuantizer(new Lucene99ScalarQuantizedVectorsWriter.FloatVectorWrapper(vectors), numVectors, similarityFunction, confidenceInterval, (byte)(bits));
        float[] expectedCorrections = new float[numVectors];
        byte[][] expectedVectors = new byte[numVectors][];
        for (int i = 0; i < numVectors; i++)
        {
            float[] vector = vectors[i];
            if (normalize)
            {
                float[] copy = new float[vector.Length];
                Array.Copy(vector, 0, copy, 0, copy.Length);
                VectorUtil.L2normalize(copy);
                vector = copy;
            }

            expectedVectors[i] = new byte[dim];
            expectedCorrections[i] = scalarQuantizer.Quantize(vector, expectedVectors[i], similarityFunction);
        }

        float[] randomlyReusedVector = new float[dim];
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetMaxBufferedDocs(numVectors + 1).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            for (int i = 0; i < numVectors; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                // randomly reuse a vector, this ensures the underlying codec doesn't rely on the array
                // reference
                float[] v;
                if (Random().NextBoolean())
                {
                    Array.Copy(vectors[i], 0, randomlyReusedVector, 0, dim);
                    v = randomlyReusedVector;
                }
                else
                {
                    v = vectors[i];
                }

                doc.Add(new KnnFloatVectorField("f", v, similarityFunction));
                w.AddDocument(doc);
            }

            w.Commit();
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                LeafReader r = GetOnlyLeafReader(reader);
                if (r is CodecReader codecReader)
                {
                    KnnVectorsReader knnVectorsReader = codecReader.GetVectorReader();
                    if (knnVectorsReader is PerFieldKnnVectorsFormat.FieldsReader fieldsReader)
                    {
                        knnVectorsReader = fieldsReader.GetFieldReader("f");
                    }

                    if (knnVectorsReader is Lucene99ScalarQuantizedVectorsReader quantizedReader)
                    {
                        AssertNotNull(quantizedReader.GetQuantizationState("f"));
                        QuantizedByteVectorValues quantizedByteVectorValues = quantizedReader.GetQuantizedVectorValues("f");
                        int docId = -1;
                        KnnVectorValues.DocIndexIterator iter = quantizedByteVectorValues.GetEnumerator();
                        for (docId = iter.NextDoc(); docId != NO_MORE_DOCS; docId = iter.NextDoc())
                        {
                            byte[] vector = quantizedByteVectorValues.VectorValue(iter.Index());
                            float offset = quantizedByteVectorValues.GetScoreCorrectionConstant(iter.Index());
                            for (int i = 0; i < dim; i++)
                            {
                                AssertEquals(vector[i], expectedVectors[docId][i]);
                            }

                            AssertEquals(offset, expectedCorrections[docId], 0.00001F);
                        }
                    }
                    else
                    {
                        Fail("reader is not Lucene99ScalarQuantizedVectorsReader");
                    }
                }
                else
                {
                    Fail("reader is not CodecReader");
                }
            }
        }
    }

    public virtual void TestToString()
    {
        FilterCodec customCodec = new AnonymousFilterCodec("foo", Codec.GetDefault());
        string expectedPattern = "Lucene99ScalarQuantizedVectorsFormat(name=Lucene99ScalarQuantizedVectorsFormat, confidenceInterval=0.9, bits=4, compress=false, flatVectorScorer=ScalarQuantizedVectorScorer(nonQuantizedDelegate=DefaultFlatVectorScorer()), rawVectorFormat=Lucene99FlatVectorsFormat(vectorsScorer=%s()))";
        var defaultScorer = Format(Locale.ROOT, expectedPattern, "DefaultFlatVectorScorer");
        var memSegScorer = Format(Locale.ROOT, expectedPattern, "Lucene99MemorySegmentFlatVectorsScorer");
        AssertThat(customCodec.KnnVectorsFormat().ToString(), Is(OneOf(defaultScorer, memSegScorer)));
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        public override KnnVectorsFormat KnnVectorsFormat()
        {
            return new Lucene99ScalarQuantizedVectorsFormat(0.9F, (byte)(4), false);
        }
    }

    public virtual void TestLimits()
    {
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99ScalarQuantizedVectorsFormat(1.1F, 7, false)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99ScalarQuantizedVectorsFormat(null, -1, false)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99ScalarQuantizedVectorsFormat(null, 5, false)));
        ExpectThrows(typeof(ArgumentException), (() => new Lucene99ScalarQuantizedVectorsFormat(null, 9, false)));
    }

    public override void TestRandomWithUpdatesAndGraph()
    {
    }

    public override void TestSearchWithVisitedLimit()
    {
    }
}