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
public class TestUniqueTermCount : LuceneTestCase
{
    internal Org.Apache.Lucene.Store.Directory dir;
    internal IndexReader reader;
    /* expected uniqueTermCount values for our documents */
    internal List<int> expected = new List();
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true);
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig(analyzer);
        config.SetMergePolicy(NewLogMergePolicy());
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
        AssertNotNull(fooNorms);
        for (int i = 0; i < reader.MaxDoc(); i++)
        {
            AssertEquals(i, fooNorms.NextDoc());
            AssertEquals(expected[i].LongValue(), fooNorms.LongValue());
        }
    }

    /// <summary>
    /// Makes a bunch of single-char tokens (the max # unique terms will at most be 26). puts the #
    /// unique terms into expected, to be checked against the norm.
    /// </summary>
    private string AddValue()
    {
        StringBuilder sb = new StringBuilder();
        HashSet<string> terms = new HashSet();
        int num = TestUtil.NextInt(Random(), 0, 255);
        for (int i = 0; i < num; i++)
        {
            sb.Append(' ');
            char term = (char)(TestUtil.NextInt(Random(), 'a', 'z'));
            sb.Append(term);
            terms.Add("" + term);
        }

        expected.Add(terms.Count);
        return sb.ToString();
    }

    /// <summary>
    /// Simple similarity that encodes maxTermFrequency directly
    /// </summary>
    internal class TestSimilarity : Similarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            return state.GetUniqueTermCount();
        }

        public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
        {
            throw new NotSupportedException();
        }
    }
}