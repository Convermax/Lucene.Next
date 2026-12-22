using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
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
public class TestLateInteractionFloatValuesSource : LuceneTestCase
{
    private static readonly int DIMENSION = 16;
    private static readonly string LATE_I_FIELD = "lateIF";
    public virtual void TestValidations()
    {
        ExpectThrows(typeof(ArgumentException), (() => new LateInteractionFloatValuesSource("fieldName", null, default)));
        ExpectThrows(typeof(ArgumentException), (() => new LateInteractionFloatValuesSource("fieldName", new float[0][], default)));
        float[][] emptyTokens = new float[1][];
        emptyTokens[0] = new float[0];
        ExpectThrows(typeof(ArgumentException), (() => new LateInteractionFloatValuesSource("fieldName", emptyTokens, default)));
        float[][] valueBad = new float[Random().NextInt(3, 12)][];
        for (int i = 0; i < valueBad.Length; i++)
        {
            if (Random().NextBoolean())
            {
                valueBad[i] = TestVectorUtil.RandomVector(DIMENSION);
            }
            else
            {
                valueBad[i] = TestVectorUtil.RandomVector(DIMENSION + 1);
            }
        }
    }

    public virtual void TestValues()
    {
        List<float[][]> corpus = new List<float[][]>();
        int numDocs = AtLeast(100);
        int numSegments = Random().NextInt(2, 5);
        VectorSimilarityFunction vectorSimilarityFunction = Enum.GetValues<VectorSimilarityFunction>()[Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length)];
        LateInteractionFloatValuesSource.ScoreFunction scoreFunction = Enum.GetValues<LateInteractionFloatValuesSource.ScoreFunction>()[Random().NextInt(Enum.GetValues<LateInteractionFloatValuesSource.ScoreFunction>().Length)];
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int id = 0;
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                for (int j = 0; j < numSegments; j++)
                {
                    for (int i = 0; i < numDocs; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        if (Random().NextInt(100) < 30)
                        {
                            // skip value for some docs to create sparse field
                            doc.Add(new IntField("has_li_vector", 0, Field.Store.YES));
                        }
                        else
                        {
                            float[][] value = CreateMultiVector();
                            corpus.Add(value);
                            doc.Add(new IntField("id", id++, Field.Store.YES));
                            doc.Add(new LateInteractionField(LATE_I_FIELD, value));
                            doc.Add(new IntField("has_li_vector", 1, Field.Store.YES));
                        }

                        w.AddDocument(doc);
                        w.Flush();
                    }
                }

                // add a segment with no vectors
                for (int i = 0; i < 10; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new IntField("has_li_vector", 0, Field.Store.YES));
                    w.AddDocument(doc);
                }

                w.Flush();
            }

            float[][] queryVector = CreateMultiVector();
            LateInteractionFloatValuesSource source = new LateInteractionFloatValuesSource(LATE_I_FIELD, queryVector, vectorSimilarityFunction, (a, b, s) => scoreFunction.Compare(a, b, s));
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    DoubleValues values = source.GetValues(ctx, null);
                    FieldInfo fi = ctx.Reader().GetFieldInfos().FieldInfo(LATE_I_FIELD);
                    if (fi == null)
                    {
                        AssertEquals(values, DoubleValues.EMPTY);
                        continue;
                    }

                    BinaryDocValues disi = ctx.Reader().GetBinaryDocValues(LATE_I_FIELD);
                    StoredFields storedFields = ctx.Reader().StoredFields();
                    while (disi.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        int doc = disi.DocID();
                        int idValue = int.Parse(storedFields.Document(doc)["id"]);
                        float[][] docVector = corpus[idValue];
                        float expected = scoreFunction.Compare(queryVector, docVector, vectorSimilarityFunction);
                        values.AdvanceExact(doc);
                        AssertEquals(expected, values.DoubleValue(), 0.0001);
                    }
                }
            }
        }
    }

    public virtual void TestSumMaxSim()
    {
        float[][] queryVector = CreateMultiVector();
        // docVector has all the token vectors in the query and some random token vectors
        float[][] docVector = new float[queryVector.Length + 4][];
        for (int i = 0; i < queryVector.Length; i++)
        {
            docVector[i] = new float[queryVector[i].Length];
            Array.Copy(queryVector[i], 0, docVector[i], 0, queryVector[i].Length);
        }

        for (int i = queryVector.Length; i < docVector.Length; i++)
        {
            docVector[i] = TestVectorUtil.RandomVector(queryVector[0].Length);
        }

        float score = LateInteractionFloatValuesSource.ScoreFunction.SUM_MAX_SIM.Compare(queryVector, docVector, VectorSimilarityFunction.COSINE);
        AssertEquals(queryVector.Length, score, 1E-5);
    }

    private float[][] CreateMultiVector()
    {
        float[][] value = new float[Random().NextInt(3, 5)][];
        for (int i = 0; i < value.Length; i++)
        {
            value[i] = TestVectorUtil.RandomVector(DIMENSION);
        }

        return value;
    }
}