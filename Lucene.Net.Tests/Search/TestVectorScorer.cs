using static Org.Apache.Lucene.Index.VectorSimilarityFunction;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Search;
public class TestVectorScorer : LuceneTestCase
{
    public virtual void TestFindAll()
    {
        VectorEncoding encoding = RandomPicks.RandomFrom(Random(), VectorEncoding.Values());
        using (Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", encoding, new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            if (!(reader.Leaves().Count == 1))
                Debug.Fail("reader.Leaves().Count==1");
            LeafReaderContext context = reader.Leaves()[0];
            VectorScorer vectorScorer;
            switch (encoding)
            {
                case BYTE:
                    vectorScorer = context.Reader().GetByteVectorValues("field").Scorer(new byte[] { 1, 2 });
                    break;
                case FLOAT32:
                    vectorScorer = context.Reader().GetFloatVectorValues("field").Scorer(new float[] { 1, 2 });
                    break;
                default:
                    throw new ArgumentException("unexpected vector encoding: " + encoding);
                    break;
            }

            DocIdSetIterator iterator = vectorScorer.GetEnumerator();
            int numDocs = 0;
            while (iterator.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                numDocs++;
            }

            AssertEquals(3, numDocs);
        }
    }

    /// <summary>
    /// Creates a new directory and adds documents with the given vectors as kNN vector fields
    /// </summary>
    private Org.Apache.Lucene.Store.Directory GetIndexStore(string field, VectorEncoding encoding, params float[] contents)
    {
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        for (int i = 0; i < contents.Length; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            if (encoding == VectorEncoding.BYTE)
            {
                byte[] v = new byte[contents[i].Length];
                for (int j = 0; j < v.Length; j++)
                {
                    v[j] = (byte)(contents[i][j]);
                }

                doc.Add(new KnnByteVectorField(field, v, EUCLIDEAN));
            }
            else
            {
                doc.Add(new KnnFloatVectorField(field, contents[i]));
            }

            doc.Add(new StringField("id", "id" + i, Field.Store.YES));
            writer.AddDocument(doc);
        }

        // Add some documents without a vector
        for (int i = 0; i < 5; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("other", "value", Field.Store.NO));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        writer.Dispose();
        return indexStore;
    }
}