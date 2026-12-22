using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using static Lucene.Search.Similarities.Similarity;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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

namespace Lucene.Tests.Search.Similarities;
public abstract class BaseSimilarityTestCase : LuceneTestCase
{
    internal static LeafReader READER;
    internal static Lucene.Store.Directory DIR;
    public BaseSimilarityTestCase()
    {
        // with norms
        DIR = NewDirectory();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetOmitNorms(true);
        if (Random().NextBoolean())
        {
            fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        }
        else
        {
            fieldType.SetIndexOptions(IndexOptions.DOCS_AND_CUSTOM_FREQS);
        }

        IndexableField field = NewField("field", "value", fieldType);
        RandomIndexWriter writer;
        if (field.FieldType().IndexOptions() == IndexOptions.DOCS_AND_CUSTOM_FREQS)
        {
            writer = new RandomIndexWriter(Random(), DIR, new MockAnalyzer(Random(), ((_) => Random().NextBoolean() ? 100 : int.MaxValue)));
        }
        else
        {
            writer = new RandomIndexWriter(Random(), DIR);
        }

        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(field);
        writer.AddDocument(doc);
        READER = GetOnlyLeafReader(writer.GetReader());
        writer.Dispose();
    }

    public override void Dispose()
    {
        base.Dispose();
        IOUtils.Dispose(READER, DIR);
        READER = null;
        DIR = null;
        ResetDefaultQueryCache();
        RestoreCPUCoreCount();
        ShutdownExecutorService();
    }

    /// <summary>
    /// Return a new similarity with all parameters randomized within valid ranges.
    /// </summary>
    protected abstract Similarity GetSimilarity(Random random);
    internal static readonly long MAXDOC_FORTESTING = 1L << 48;
    // must be at least MAXDOC_FORTESTING + int.MaxValue
    internal static readonly long MAXTOKENS_FORTESTING = 1L << 49;
    /// <summary>
    /// returns a random corpus that is at least possible given the norm value for a single document.
    /// </summary>
    internal static FieldStats NewCorpus(Random random, int norm)
    {
        // lower bound of tokens in the collection (you produced this norm somehow)
        int lowerBound;
        if (norm == 0)
        {
            // norms are omitted, but there must have been at least one token to produce that norm
            lowerBound = 1;
        }
        else
        {
            // minimum value that would decode to such a norm
            lowerBound = SmallFloat.Byte4ToInt((byte)(norm));
        }

        long maxDoc;
        switch (random.NextInt(6))
        {
            case 0:
                // 1 doc collection
                maxDoc = 1;
                break;
            case 1:
                // 2 doc collection
                maxDoc = 2;
                break;
            case 2:
                // tiny collection
                maxDoc = TestUtil.NextLong(random, 3, 16);
                break;
            case 3:
                // small collection
                maxDoc = TestUtil.NextLong(random, 16, 100000);
                break;
            case 4:
                // big collection
                maxDoc = TestUtil.NextLong(random, 100000, MAXDOC_FORTESTING);
                break;
            default:
                // yuge collection
                maxDoc = MAXDOC_FORTESTING;
                break;
        }

        long docCount;
        switch (random.NextInt(3))
        {
            case 0:
                // sparsest field
                docCount = 1;
                break;
            case 1:
                // sparse field
                docCount = TestUtil.NextLong(random, 1, maxDoc);
                break;
            default:
                // fully populated
                docCount = maxDoc;
                break;
        }

        // random docsize: but can't require docs to have > 2B tokens
        long upperBound;
        try
        {
            upperBound = Math.Min(MAXTOKENS_FORTESTING, checked(docCount * int.MaxValue));
        }
        catch (ArithmeticException _)
        {
            upperBound = MAXTOKENS_FORTESTING;
        }

        long sumDocFreq;
        switch (random.NextInt(3))
        {
            case 0:
                // shortest possible docs
                sumDocFreq = docCount;
                break;
            case 1:
                // biggest possible docs
                sumDocFreq = upperBound + 1 - lowerBound;
                break;
            default:
                // random docsize
                sumDocFreq = TestUtil.NextLong(random, docCount, upperBound + 1 - lowerBound);
                break;
        }

        long sumTotalTermFreq;
        switch (random.NextInt(4))
        {
            case 0:
                // term frequencies were omitted
                sumTotalTermFreq = sumDocFreq;
                break;
            case 1:
                // no repetition of terms (except to satisfy this norm)
                sumTotalTermFreq = sumDocFreq - 1 + lowerBound;
                break;
            case 2:
                // maximum repetition of terms
                sumTotalTermFreq = upperBound;
                break;
            default:
                // random repetition
                if (!(sumDocFreq - 1 + lowerBound <= upperBound))
                    throw new InvalidOperationException("sumDocFreq-1+lowerBound<=upperBound");
                sumTotalTermFreq = TestUtil.NextLong(random, sumDocFreq - 1 + lowerBound, upperBound);
                break;
        }

        return new FieldStats("field", maxDoc, docCount, sumTotalTermFreq, sumDocFreq);
    }

    private static readonly BytesRef TERM = new BytesRef("term");
    /// <summary>
    /// returns new random term, that fits within the bounds of the corpus
    /// </summary>
    internal static TermStats NewTerm(Random random, FieldStats corpus)
    {
        long docFreq;
        switch (random.NextInt(3))
        {
            case 0:
                // rare term
                docFreq = 1;
                break;
            case 1:
                // common term
                docFreq = corpus.docCount;
                break;
            default:
                // random specificity
                docFreq = TestUtil.NextLong(random, 1, corpus.docCount);
                break;
        }

        long totalTermFreq;
        // can't require docs to have > 2B tokens
        long upperBound;
        try
        {
            upperBound = Math.Min(corpus.sumTotalTermFreq, checked(docFreq * int.MaxValue));
        }
        catch (ArithmeticException _)
        {
            upperBound = corpus.sumTotalTermFreq;
        }

        if (corpus.sumTotalTermFreq == corpus.sumDocFreq)
        {
            // omitTF
            totalTermFreq = docFreq;
        }
        else
        {
            switch (random.NextInt(3))
            {
                case 0:
                    // no repetition
                    totalTermFreq = docFreq;
                    break;
                case 1:
                    // maximum repetition
                    totalTermFreq = upperBound;
                    break;
                default:
                    // random repetition
                    totalTermFreq = TestUtil.NextLong(random, docFreq, upperBound);
                    break;
            }
        }

        return new TermStats(TERM, docFreq, totalTermFreq);
    }

    /// <summary>
    /// Tests scoring across a bunch of random terms/corpora/frequencies for each possible document
    /// length. It does the following checks:
    /// 
    /// <ul>
    ///   <li>scores are non-negative and finite.
    ///   <li>score matches the explanation exactly.
    ///   <li>internal explanations calculations are sane (e.g. sum of: and so on actually compute
    ///       sums)
    ///   <li>scores don't decrease as term frequencies increase: e.g. score(freq=N + 1) &gt;=
    ///       score(freq=N)
    ///   <li>scores don't decrease as documents get shorter, e.g. score(len=M) &gt;= score(len=M+1)
    ///   <li>scores don't decrease as terms get rarer, e.g. score(term=N) &gt;= score(term=N+1)
    ///   <li>scoring works for floating point frequencies (e.g. sloppy phrase and span queries will
    ///       work)
    ///   <li>scoring works for reasonably large 64-bit statistic values (e.g. distributed search will
    ///       work)
    ///   <li>scoring works for reasonably large boost values (0 .. int.MaxValue, e.g. query
    ///       boosts will work)
    ///   <li>scoring works for parameters randomized within valid ranges (see {@link
    ///       #getSimilarity(Random)})
    /// </ul>
    /// </summary>
    public virtual void TestRandomScoring()
    {
        Random random = Random();
        int iterations = AtLeast(1);
        for (int i = 0; i < iterations; i++)
        {
            // pull a new similarity to switch up parameters
            Similarity similarity = GetSimilarity(random);
            for (int j = 0; j < 3; j++)
            {
                // for each norm value...
                for (int k = 1; k < 256; k++)
                {
                    FieldStats corpus = NewCorpus(random, k);
                    for (int l = 0; l < 10; l++)
                    {
                        TermStats term = NewTerm(random, corpus);
                        float freq;
                        if (term.totalTermFreq == term.docFreq)
                        {
                            // omit TF
                            freq = 1;
                        }
                        else if (term.docFreq == 1)
                        {
                            // only one document, all the instances must be here.
                            freq = checked((int)term.totalTermFreq);
                        }
                        else
                        {
                            // there is at least one other document, and those must have at least 1 instance each.
                            int upperBound = checked((int)Math.Min(term.totalTermFreq - term.docFreq + 1, int.MaxValue));
                            if (random.NextBoolean())
                            {
                                // integer freq
                                switch (random.NextInt(3))
                                {
                                    case 0:
                                        // smallest freq
                                        freq = 1;
                                        break;
                                    case 1:
                                        // largest freq
                                        freq = upperBound;
                                        break;
                                    default:
                                        // random freq
                                        freq = TestUtil.NextInt(random, 1, upperBound);
                                        break;
                                }
                            }
                            else
                            {
                                // float freq
                                float freqCandidate;
                                switch (random.NextInt(2))
                                {
                                    case 0:
                                        // smallest freq
                                        freqCandidate = float.Epsilon;
                                        break;
                                    default:
                                        // random freq
                                        freqCandidate = upperBound * random.NextFloat();
                                        break;
                                }

                                // we need to be 2nd float value at a minimum, the pairwise test will check
                                // MIN_VALUE in this case.
                                // this avoids testing frequencies of 0 which seem wrong to allow (we should enforce
                                // computeSlopFactor etc)
                                if (freqCandidate <= float.Epsilon)
                                {
                                    freqCandidate = MathUtils.NextUp(float.Epsilon);
                                }

                                freq = freqCandidate;
                            }
                        }

                        // we just limit the test to "reasonable" boost values but don't enforce this anywhere.
                        // too big, and you are asking for overflow. that's hard for a sim to enforce (but
                        // definitely possible)
                        // for now, we just want to detect overflow where its a real bug/hazard in the
                        // computation with reasonable inputs.
                        float boost;
                        switch (random.NextInt(5))
                        {
                            case 0:
                                // minimum value (not enforced)
                                boost = 0F;
                                break;
                            case 1:
                                // tiny value
                                boost = float.Epsilon;
                                break;
                            case 2:
                                // no-op value (sometimes treated special in explanations)
                                boost = 1F;
                                break;
                            case 3:
                                // maximum value (not enforceD)
                                boost = int.MaxValue;
                                break;
                            default:
                                // random value
                                boost = random.NextFloat() * int.MaxValue;
                                break;
                        }

                        DoTestScoring(similarity, corpus, term, boost, freq, k);
                    }
                }
            }
        }
    }

    /// <summary>
    /// runs for a single test case, so that if you hit a test failure you can write a reproducer just
    /// for that scenario
    /// </summary>
    private static void DoTestScoring(Similarity similarity, FieldStats corpus, TermStats term, float boost, float freq, int norm)
    {
        bool success = false;
        Lucene.Search.Similarities.Similarity.SimScorer scorer = similarity.Scorer(boost, corpus, term);
        try
        {
            float maxScore = scorer.Score(float.MaxValue, 1);
            AssertFalse("maxScore is NaN", float.IsNaN(maxScore));
            float score = scorer.Score(freq, norm);
            // check that score isn't infinite or negative
            AssertTrue("infinite/NaN score: " + score, float.IsFinite(score));
            if (!(similarity is IndriDirichletSimilarity))
            {
                AssertTrue("negative score: " + score, score >= 0);
            }

            AssertTrue("greater than maxScore: " + score + ">" + maxScore, score <= maxScore);
            // check explanation matches
            Explanation explanation = scorer.Explain(Explanation.Match(freq, "freq, occurrences of term within document"), norm);
            if (score != explanation.GetValue().DoubleValue())
            {
                Fail("expected: " + score + ", got: " + explanation);
            }

            if (Rarely())
            {
                CheckHits.VerifyExplanation("<test query>", 0, score, true, explanation);
            }

            // check score(freq-1), given the same norm it should be <= score(freq) [scores non-decreasing
            // for more term occurrences]
            float prevFreq;
            if (Random().NextBoolean() && freq == (int)(freq) && freq > 1 && term.docFreq > 1)
            {
                // previous in integer space
                prevFreq = freq - 1;
            }
            else
            {
                // previous in float space (e.g. for sloppyPhrase)
                prevFreq = MathUtils.NextDown(freq);
            }

            float prevScore = scorer.Score(prevFreq, norm);
            // check that score isn't infinite or negative
            AssertTrue(float.IsFinite(prevScore));
            if (!(similarity is IndriDirichletSimilarity))
            {
                AssertTrue(prevScore >= 0);
            }

            // check explanation matches
            Explanation prevExplanation = scorer.Explain(Explanation.Match(prevFreq, "freq, occurrences of term within document"), norm);
            if (prevScore != prevExplanation.GetValue().DoubleValue())
            {
                Fail("expected: " + prevScore + ", got: " + prevExplanation);
            }

            if (Rarely())
            {
                CheckHits.VerifyExplanation("test query (prevFreq)", 0, prevScore, true, prevExplanation);
            }

            if (prevScore > score)
            {
                DummySystem.@out.Println(prevExplanation);
                DummySystem.@out.Println(explanation);
                Fail("score(" + prevFreq + ")=" + prevScore + " > score(" + freq + ")=" + score);
            }

            // check score(norm-1), given the same freq it should be >= score(norm) [scores non-decreasing
            // as docs get shorter]
            if (norm > 1)
            {
                float prevNormScore = scorer.Score(freq, norm - 1);
                // check that score isn't infinite or negative
                AssertTrue(float.IsFinite(prevNormScore));
                if (!(similarity is IndriDirichletSimilarity))
                {
                    AssertTrue(prevNormScore >= 0);
                }

                // check explanation matches
                Explanation prevNormExplanation = scorer.Explain(Explanation.Match(freq, "freq, occurrences of term within document"), norm - 1);
                if (prevNormScore != prevNormExplanation.GetValue().DoubleValue())
                {
                    Fail("expected: " + prevNormScore + ", got: " + prevNormExplanation);
                }

                if (Rarely())
                {
                    CheckHits.VerifyExplanation("test query (prevNorm)", 0, prevNormScore, true, prevNormExplanation);
                }

                if (prevNormScore < score)
                {
                    DummySystem.@out.Println(prevNormExplanation);
                    DummySystem.@out.Println(explanation);
                    Fail("score(" + freq + "," + (norm - 1) + ")=" + prevNormScore + " < score(" + freq + "," + norm + ")=" + score);
                }
            }

            // check score(term-1), given the same freq/norm it should be >= score(term) [scores
            // non-decreasing as terms get rarer]
            if (term.docFreq > 1 && freq < term.totalTermFreq)
            {
                TermStats prevTerm = new TermStats(term.Term(), term.DocFreq() - 1, term.TotalTermFreq() - 1);
                Lucene.Search.Similarities.Similarity.SimScorer prevTermScorer = similarity.Scorer(boost, corpus, term);
                float prevTermScore = prevTermScorer.Score(freq, norm);
                // check that score isn't infinite or negative
                AssertTrue(float.IsFinite(prevTermScore));
                if (!(similarity is IndriDirichletSimilarity))
                {
                    AssertTrue(prevTermScore >= 0);
                }

                // check explanation matches
                Explanation prevTermExplanation = prevTermScorer.Explain(Explanation.Match(freq, "freq, occurrences of term within document"), norm);
                if (prevTermScore != prevTermExplanation.GetValue().DoubleValue())
                {
                    Fail("expected: " + prevTermScore + ", got: " + prevTermExplanation);
                }

                if (Rarely())
                {
                    CheckHits.VerifyExplanation("test query (prevTerm)", 0, prevTermScore, true, prevTermExplanation);
                }

                if (prevTermScore < score)
                {
                    DummySystem.@out.Println(prevTermExplanation);
                    DummySystem.@out.Println(explanation);
                    Fail("score(" + freq + "," + (prevTerm) + ")=" + prevTermScore + " < score(" + freq + "," + term + ")=" + score);
                }
            }

            success = true;
        }
        finally
        {
            if (!success)
            {
                DummySystem.@out.Println(similarity);
                DummySystem.@out.Println(corpus);
                DummySystem.@out.Println(term);
                if (norm == 0)
                {
                    DummySystem.@out.Println("norms=omitted");
                }
                else
                {
                    DummySystem.@out.Println("norm=" + norm + " (doc length ~ " + SmallFloat.Byte4ToInt((byte)(norm)) + ")");
                }

                DummySystem.@out.Println("freq=" + freq);
            }
        }
    }

    public virtual void TestBulkScore()
    {
        Random random = Random();
        Similarity similarity = GetSimilarity(random);
        FieldStats corpus = NewCorpus(random, 1);
        TermStats term = NewTerm(random, corpus);
        Lucene.Search.Similarities.Similarity.SimScorer scorer = similarity.Scorer(Random().NextFloat(5F), corpus, term);
        BulkSimScorer bulkScorer = scorer.AsBulkSimScorer();
        int freqUpperBound = Math.ToIntExact(Math.Min(term.TotalTermFreq() - term.DocFreq() + 1, int.MaxValue));
        float[] freqs = new float[0];
        long[] norms = new long[0];
        float[] scores = new float[0];
        int iters = AtLeast(3);
        for (int iter = 0; iter < iters; ++iter)
        {
            int size = TestUtil.NextInt(random, 0, 200);
            if (size > freqs.Length)
            {
                freqs = new float[ArrayUtil.Oversize(size, sizeof(float))];
                norms = new long[freqs.Length];
                scores = new float[freqs.Length];
            }

            for (int i = 0; i < size; ++i)
            {
                freqs[i] = TestUtil.NextInt(random, 1, freqUpperBound);
                norms[i] = TestUtil.NextLong(random, 1, 255);
            }

            float[] expectedScores = new float[size];
            for (int i = 0; i < size; ++i)
            {
                expectedScores[i] = scorer.Score(freqs[i], norms[i]);
            }

            bulkScorer.Score(size, freqs, norms, scores);
            AssertArrayEquals(expectedScores, ArrayUtil.CopyOfSubArray(scores, 0, size), 0F);
        }
    }
}