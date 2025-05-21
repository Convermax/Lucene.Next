using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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

namespace Org.Apache.Lucene.Index;
public class TestMaxTermFrequency : LuceneTestCase
{
    internal Org.Apache.Lucene.Store.Directory dir;
    internal IndexReader reader;
    /* expected maxTermFrequency values for our documents */
    internal List<int> expected = new List();
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true)).SetMergePolicy(NewLogMergePolicy());
        config.SetSimilarity(new TestSimilarity());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field foo = NewTextField("foo", "", Field.Store.NO);
        doc.Add(foo);
        for (int i = 0; i < 100; i++)
        {
            foo.SetStringValue(AddValue());
            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        writer.Dispose();
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    public virtual void Test()
    {
        NumericDocValues fooNorms = MultiDocValues.GetNormValues(reader, "foo");
        for (int i = 0; i < reader.MaxDoc(); i++)
        {
            AssertEquals(i, fooNorms.NextDoc());
            AssertEquals(expected[i].IntValue(), fooNorms.LongValue() & 0xff);
        }
    }

    /// <summary>
    /// Makes a bunch of single-char tokens (the max freq will at most be 255). shuffles them around,
    /// and returns the whole list with DummyArrays.toString(). This works fine because we use
    /// lettertokenizer. puts the max-frequency term into expected, to be checked against the norm.
    /// </summary>
    private string AddValue()
    {
        IList<string> terms = new List();
        int maxCeiling = TestUtil.NextInt(Random(), 0, 255);
        int max = 0;
        for (char ch = 'a'; ch <= 'z'; ch++)
        {
            int num = TestUtil.NextInt(Random(), 0, maxCeiling);
            for (int i = 0; i < num; i++)
                terms.Add(Character.ToString(ch));
            max = Math.Max(max, num);
        }

        expected.Add(max);
        Collections.Shuffle(terms, Random());
        return DummyArrays.ToString(terms.ToArray(new string[terms.Count]));
    }

    /// <summary>
    /// Simple similarity that encodes maxTermFrequency directly as a byte
    /// </summary>
    internal class TestSimilarity : Similarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            return state.GetMaxTermFrequency();
        }

        public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
        {
            return new AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer();
        }

        private sealed class AnonymousOrgApacheLuceneSearchSimilaritiesSimilaritySimScorer : Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer
        {
            public override float Score(float freq, long norm)
            {
                return 0;
            }
        }
    }
}