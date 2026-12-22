using static Lucene.Search.LateInteractionFloatValuesSource;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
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

namespace Lucene.Search;
public class TestLateInteractionRescorer : LuceneTestCase
{
    private readonly string LATE_I_FIELD = "li_vector";
    private readonly string KNN_FIELD = "knn_vector";
    private readonly int DIMENSION = 16;
    public virtual void TestBasic()
    {
        List<float[][]> corpus = new List<float[][]>();
        VectorSimilarityFunction vectorSimilarityFunction = Enum.GetValues<VectorSimilarityFunction>()[Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length)];
        ScoreFunction scoreFunction = ScoreFunction.SUM_MAX_SIM;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            IndexMultiVectors(dir, corpus);
            float[][] lateIQueryVector = CreateMultiVector(DIMENSION);
            float[] knnQueryVector = RandomFloatVector(DIMENSION, Random());
            KnnFloatVectorQuery knnQuery = new KnnFloatVectorQuery(KNN_FIELD, knnQueryVector, 50);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                int topN = 10;
                IndexSearcher s = new IndexSearcher(reader);
                TopDocs knnHits = s.Search(knnQuery, 5 * topN);
                LateInteractionRescorer rescorer = LateInteractionRescorer.Create(LATE_I_FIELD, lateIQueryVector, vectorSimilarityFunction);
                TopDocs rerankedHits = rescorer.Rescore(s, knnHits, topN);
                HashSet<int> knnHitDocs = DummyArrays.Stream(knnHits.scoreDocs).Map(((k) => k.doc)).Collect(Collectors.ToSet<int>());
                AssertEquals(topN, rerankedHits.scoreDocs.Length);
                StoredFields storedFields = reader.StoredFields();
                for (int i = 0; i < rerankedHits.scoreDocs.Length; i++)
                {
                    AssertTrue(knnHitDocs.Contains(rerankedHits.scoreDocs[i].doc));
                    int idValue = int.Parse(storedFields.Document(rerankedHits.scoreDocs[i].doc)["id"]);
                    float[][] docVector = corpus[idValue];
                    float expected = scoreFunction.Compare(lateIQueryVector, docVector, vectorSimilarityFunction);
                    AssertEquals(expected, rerankedHits.scoreDocs[i].score, 1E-4F);
                    if (i > 0)
                    {
                        AssertTrue(rerankedHits.scoreDocs[i].score <= rerankedHits.scoreDocs[i - 1].score);
                    }
                }
            }
        }
    }

    public virtual void TestMissingLateIValues()
    {
        List<float[][]> corpus = new List<float[][]>();
        VectorSimilarityFunction vectorSimilarityFunction = Enum.GetValues<VectorSimilarityFunction>()[Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length)];
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            IndexMultiVectors(dir, corpus);
            float[][] lateIQueryVector = CreateMultiVector(DIMENSION);
            float[] knnQueryVector = RandomFloatVector(DIMENSION, Random());
            KnnFloatVectorQuery knnQuery = new KnnFloatVectorQuery(KNN_FIELD, knnQueryVector, 50);
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                int topN = 10;
                IndexSearcher s = new IndexSearcher(reader);
                TopDocs knnHits = s.Search(knnQuery, 5 * topN);
                LateInteractionRescorer rescorer = LateInteractionRescorer.Create("bad-test-field", lateIQueryVector, vectorSimilarityFunction);
                TopDocs rerankedHits = rescorer.Rescore(s, knnHits, topN);
                HashSet<int> knnHitDocs = DummyArrays.Stream(knnHits.scoreDocs).Map(((k) => k.doc)).Collect(Collectors.ToSet<int>());
                AssertEquals(topN, rerankedHits.scoreDocs.Length);
                for (int i = 0; i < rerankedHits.scoreDocs.Length; i++)
                {
                    AssertTrue(knnHitDocs.Contains(rerankedHits.scoreDocs[i].doc));
                    AssertEquals(0F, rerankedHits.scoreDocs[i].score, 1E-5);
                }

                LateInteractionRescorer rescorerWithFallback = LateInteractionRescorer.WithFallbackToFirstPassScore("bad-test-field", lateIQueryVector, vectorSimilarityFunction);
                knnHits = s.Search(knnQuery, 5 * topN);
                rerankedHits = rescorerWithFallback.Rescore(s, knnHits, topN);
                knnHitDocs = DummyArrays.Stream(knnHits.scoreDocs).Map(((k) => k.doc)).Collect(Collectors.ToSet<int>());
                AssertEquals(topN, rerankedHits.scoreDocs.Length);
                for (int i = 0; i < rerankedHits.scoreDocs.Length; i++)
                {
                    AssertTrue(knnHitDocs.Contains(rerankedHits.scoreDocs[i].doc));
                    AssertEquals(knnHits.scoreDocs[i].score, rerankedHits.scoreDocs[i].score, 1E-5);
                }
            }
        }
    }

    private void IndexMultiVectors(Lucene.Store.Directory dir, List<float[][]> corpus)
    {
        int numDocs = AtLeast(100);
        int numSegments = Random().NextInt(2, 5);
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
                        float[][] value = CreateMultiVector(DIMENSION);
                        corpus.Add(value);
                        doc.Add(new IntField("id", id++, Field.Store.YES));
                        doc.Add(new LateInteractionField(LATE_I_FIELD, value));
                        doc.Add(new KnnFloatVectorField(KNN_FIELD, RandomFloatVector(DIMENSION, Random())));
                        doc.Add(new IntField("has_li_vector", 1, Field.Store.YES));
                    }

                    w.AddDocument(doc);
                    w.Flush();
                }
            }

            // add a segment with no vectors
            for (int i = 0; i < 100; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new IntField("has_li_vector", 0, Field.Store.YES));
                w.AddDocument(doc);
            }

            w.Flush();
        }
    }

    private float[][] CreateMultiVector(int dimension)
    {
        float[][] value = new float[Random().NextInt(2, 5)][];
        for (int i = 0; i < value.Length; i++)
        {
            value[i] = RandomFloatVector(dimension, Random());
        }

        return value;
    }

    private float[] RandomFloatVector(int dimension, Random random)
    {
        float[] vector = new float[dimension];
        for (int i = 0; i < dimension; i++)
        {
            vector[i] = random.NextFloat();
        }

        return vector;
    }
}