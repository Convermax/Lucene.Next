using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Codecs.Vector;
using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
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

namespace Org.Apache.Lucene.Document;
[TimeoutSuite(millis: 86400000)]
[Monster("takes ~10 minutes and needs extra heap, disk space, file handles")]
public class TestManyKnnDocs : LuceneTestCase
{
    public virtual void TestLargeSegment()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig();
        iwc.SetCodec(new ConfigurableMCodec(128)); // Make sure to use the ConfigurableMCodec instead of a random one
        // Use a 64MB buffer to create larger initial segments
        iwc.SetRAMBufferSizeMB(64);
        TieredMergePolicy mp = new TieredMergePolicy();
        // avoid intermediate merges (waste of time with HNSW?)
        mp.SetMaxMergeAtOnce(256);
        // only merge once at the end when we ask
        mp.SetSegmentsPerTier(256);
        iwc.SetMergePolicy(mp);
        string fieldName = "field";
        VectorSimilarityFunction similarityFunction = VectorSimilarityFunction.DOT_PRODUCT;
        using (Org.Apache.Lucene.Store.Directory dir = FSDirectory.Open(CreateTempDir("ManyKnnVectorDocs")))
        using (Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc))
        {
            int numVectors = 2088992;
            float[] vector = new float[1];
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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