using static Lucene.Index.VectorSimilarityFunction;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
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
public class TestVectorScorer : LuceneTestCase
{
    public virtual void TestFindAll()
    {
        VectorEncoding encoding = RandomPicks.RandomFrom(Random(), Enum.GetValues<VectorEncoding>());
        using (Lucene.Store.Directory indexStore = GetIndexStore("field", encoding, new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            if (Asserts.Enabled && !(reader.Leaves().Count == 1))
                throw new InvalidOperationException("reader.Leaves().Count==1");
            LeafReaderContext context = reader.Leaves()[0];
            VectorScorer vectorScorer;
            switch (encoding)
            {
                case VectorEncoding.BYTE:
                    vectorScorer = context.Reader().GetByteVectorValues("field").Scorer(new byte[] { 1, 2 });
                    break;
                case VectorEncoding.FLOAT16:
                    Float16VectorValues val = context.Reader().GetFloat16VectorValues("field");
                    vectorScorer = val.Scorer(new short[] { FloatUtils.FloatToFloat16(1F), FloatUtils.FloatToFloat16(2F) });
                    break;
                case VectorEncoding.FLOAT32:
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

    public virtual void TestBulkDoesNotEagerlyAdvanceIterator()
    {
        FixedBitSet bits = new FixedBitSet(10);
        bits.Set(2);
        bits.Set(5);
        bits.Set(7);
        BitSetIterator sharedIterator = new BitSetIterator(bits, bits.Cardinality());
        VectorScorer scorer = new AnonymousVectorScorer(sharedIterator);

        AssertEquals(-1, scorer.GetEnumerator().DocID());
        scorer.Bulk(null); // constructing a Bulk must not have any observable side effect
        AssertEquals(-1, scorer.GetEnumerator().DocID());

        FixedBitSet matchBits = new FixedBitSet(10);
        matchBits.Set(2);
        matchBits.Set(7);
        scorer.Bulk(new BitSetIterator(matchBits, matchBits.Cardinality()));
        AssertEquals(-1, scorer.GetEnumerator().DocID());
    }

    private sealed class AnonymousVectorScorer(BitSetIterator sharedIterator) : VectorScorer
    {
        public float Score()
        {
            return 1F;
        }

        public DocIdSetIterator GetEnumerator()
        {
            return sharedIterator;
        }
    }

    /// <summary>
    /// Creates a new directory and adds documents with the given vectors as kNN vector fields
    /// </summary>
    private Lucene.Store.Directory GetIndexStore(string field, VectorEncoding encoding, params float[][] contents)
    {
        Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        for (int i = 0; i < contents.Length; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (encoding == VectorEncoding.BYTE)
            {
                byte[] v = new byte[contents[i].Length];
                for (int j = 0; j < v.Length; j++)
                {
                    v[j] = (byte)(int)(contents[i][j]);
                }

                doc.Add(new KnnByteVectorField(field, v, EUCLIDEAN));
            }
            else if (encoding == VectorEncoding.FLOAT16)
            {
                short[] v = new short[contents[i].Length];
                for (int j = 0; j < v.Length; j++)
                {
                    v[j] = FloatUtils.FloatToFloat16(contents[i][j]);
                }

                doc.Add(new KnnFloat16VectorField(field, v, EUCLIDEAN));
            }
            else
            {
                doc.Add(new KnnFloatVectorField(field, contents[i], EUCLIDEAN));
            }

            doc.Add(new StringField("id", "id" + i, Field.Store.YES));
            writer.AddDocument(doc);
        }

        // Add some documents without a vector
        for (int i = 0; i < 5; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("other", "value", Field.Store.NO));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        writer.Dispose();
        return indexStore;
    }
}