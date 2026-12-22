using Lucene.Document;
using static Lucene.Document.Field;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Search;
public class TestScorerUtil : LuceneTestCase
{
    public virtual void TestLikelyFixedBits()
    {
        AssertNull(ScorerUtil.LikelyLiveDocs(null));
        Bits bits1 = new SparseFixedBitSet(10);
        AssertNotSame(bits1, ScorerUtil.LikelyLiveDocs(bits1));
        Bits bits2 = new Bits.MatchAllBits(10);
        AssertNotSame(bits2, ScorerUtil.LikelyLiveDocs(bits2));
        AssertEquals(ScorerUtil.LikelyLiveDocs(bits1).GetType(), ScorerUtil.LikelyLiveDocs(bits2).GetType());
        using (Lucene.Store.Directory dir = new ByteBuffersDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec()).SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "1", Field.Store.NO));
            w.AddDocument(doc);
            doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "2", Field.Store.NO));
            w.AddDocument(doc);
            w.DeleteDocuments(new Term("id", "1"));
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w))
            {
                LeafReader leafReader = reader.Leaves()[0].Reader();
                Bits acceptDocs = leafReader.GetLiveDocs();
                AssertNotNull(acceptDocs);
                AssertSame(acceptDocs, ScorerUtil.LikelyLiveDocs(acceptDocs));
            }
        }
    }

    [AwaitsFix(bugUrl: "https://github.com/apache/lucene/issues/14303")]
    public virtual void TestLikelyImpactsEnum()
    {
        DocIdSetIterator iterator = DocIdSetIterator.All(10);
        AssertTrue(ScorerUtil.LikelyImpactsEnum(iterator) is FilterDocIdSetIterator);
        using (Lucene.Store.Directory dir = new ByteBuffersDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec())))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new FeatureField("field", "value", 1F));
            w.AddDocument(doc);
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w))
            {
                LeafReader leafReader = reader.Leaves()[0].Reader();
                Lucene.Index.TermsEnum te = leafReader.Terms("field").GetEnumerator();
                AssertTrue(te.SeekExact(new BytesRef("value")));
                ImpactsEnum ie = te.Impacts(PostingsEnum.FREQS);
                AssertSame(ie, ScorerUtil.LikelyImpactsEnum(ie));
            }
        }
    }

    public virtual void TestMinRequiredScore()
    {
        int iters = AtLeast(10000);
        for (int iter = 0; iter < iters; iter++)
        {
            double maxRemainingScore = Random().NextDouble();
            float minCompetitiveScore = Random().NextFloat();
            int numScorers = Random().NextInt(1, 1000);
            double minRequiredScore = ScorerUtil.MinRequiredScore(maxRemainingScore, minCompetitiveScore, numScorers);
            if (minCompetitiveScore < maxRemainingScore)
            {
                AssertTrue(minRequiredScore <= 0);
            }
            else
            {
                // The value before minRequiredScore must not be able to produce a score >=
                // minCompetitiveScore.
                AssertThat((float)(MathUtil.SumUpperBound(MathUtils.NextDown(minRequiredScore) + maxRemainingScore, numScorers)), LessThan(minCompetitiveScore));
            }

            // NOTE: we need to assert the internal while loop ends within an acceptable iterations. But
            // it seems there is no easy way to do this assertion, so the assertion below relies on the
            // internal implementation detail of ScorerUtil.minRequiredScore
            double initialMinRequiredScore = minCompetitiveScore - maxRemainingScore;
            double subtraction = MathUtils.Ulp(minCompetitiveScore);
            int expectConverge = 10;
            for (int i = 0; i < expectConverge; i++)
            {
                initialMinRequiredScore -= subtraction;
            }

            AssertTrue(initialMinRequiredScore <= minRequiredScore);
        }
    }
}