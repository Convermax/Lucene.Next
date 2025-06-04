using static Lucene.Index.VectorSimilarityFunction;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Codecs.Vector;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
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

namespace Lucene.Document;
[TimeoutSuite(millis: 86400000)]
[Monster("takes ~10 minutes and needs extra heap, disk space, file handles")]
public class TestManyKnnDocs : LuceneTestCase
{
    public virtual void TestSameVectorIndexedMultipleTimes()
    {
        using (Lucene.Store.Directory d = NewDirectory())
        {
            float[] vector = new float[16];
            DummyArrays.Fill(vector, 0.5F);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(d, new Lucene.Index.IndexWriterConfig()))
            {
                for (int j = 1; j <= 100000; j++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new KnnFloatVectorField("field", vector, DOT_PRODUCT));
                    w.AddDocument(doc);
                    if (j % 1000 == 0)
                    {
                        w.Flush();
                    }
                }

                w.Commit();
            }
        }
    }

    public virtual void TestLargeSegment()
    {
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetCodec(new ConfigurableMCodec(128)); // Make sure to use the ConfigurableMCodec instead of a random one
        // Use a 64MB buffer to create larger initial segments
        iwc.SetRAMBufferSizeMB(64);
        TieredMergePolicy mp = new TieredMergePolicy();
        // only merge once at the end when we ask
        mp.SetSegmentsPerTier(256);
        iwc.SetMergePolicy(mp);
        string fieldName = "field";
        VectorSimilarityFunction similarityFunction = DOT_PRODUCT;
        using (Lucene.Store.Directory dir = FSDirectory.Open(CreateTempDir("ManyKnnVectorDocs")))
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
        {
            int numVectors = 2088992;
            float[] vector = new float[1];
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new KnnFloatVectorField(fieldName, vector, similarityFunction));
            for (int i = 0; i < numVectors; i++)
            {
                vector[0] = (i % 256);
                iw.AddDocument(doc);
            }

            // merge to single segment and then verify
            iw.ForceMerge(1);
            iw.Commit();
            IndexSearcher searcher = new IndexSearcher(DirectoryReader.Open(dir));
            TopDocs docs = searcher.Search(new KnnFloatVectorQuery("field", new float[] { 120 }, 10), 5);
            AssertEquals(5, docs.scoreDocs.Length);
        }
    }
}