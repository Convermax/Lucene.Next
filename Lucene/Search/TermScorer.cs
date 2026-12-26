using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Lucene.Codecs.Lucene104;
using Lucene.Search.Similarities;
using Lucene.Index;
using Lucene.Util;
using static Lucene.Search.Similarities.Similarity;

namespace Lucene.Search;

/// <summary>
/// Expert: A <c>Scorer</c> for documents matching a <c>Term</c>.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class TermScorer : Scorer
{
    private readonly PostingsEnum postingsEnum;
    private readonly DocIdSetIterator iterator;
    private readonly Similarity.SimScorer scorer;
    private readonly IBulkSimScorer bulkScorer;
    private readonly NumericDocValues norms;
    private readonly ImpactsDISI impactsDisi;
    private readonly MaxScoreCache maxScoreCache;
    private long[] normValues = LongsRef.EmptyLongs;

    // The way to a score without a call at each step, see Score()
    private readonly Lucene104PostingsReader.BlockPostingsEnum directPostings; // null if they or the norms are of another kind
    private readonly NormsAhead directNorms; // null also if the field has no norms
    private readonly float[] rawTable, normTable; // the factors of a score by frequency and by norm, if the similarity has them

    // The scores of many documents at once, see ScoreBlock()
    private readonly NormsAhead.Dense blockNorms;
    private readonly BM25Similarity.BM25Scorer bm25;
    private readonly TFIDFSimilarity.TFIDFScorer tfidf;
    private float[] factors = [], scores = [];
    private int[] places = [], freqs = [], docs = [];

    /// <summary>
    /// Construct a <see cref="TermScorer"/> that will iterate all documents.
    /// </summary>
    public TermScorer(PostingsEnum postingsEnum, Similarity.SimScorer scorer, NumericDocValues norms)
    {
        iterator = this.postingsEnum = postingsEnum;
        ImpactsEnum impactsEnum = new SlowImpactsEnum(postingsEnum);
        maxScoreCache = new MaxScoreCache(impactsEnum, scorer);
        impactsDisi = null;
        this.scorer = scorer;
        this.norms = norms;
        this.bulkScorer = scorer.AsBulkSimScorer();
        (directPostings, directNorms, rawTable, normTable) = FindDirectWay(postingsEnum, scorer, norms);
        bm25 = scorer as BM25Similarity.BM25Scorer;
        tfidf = scorer as TFIDFSimilarity.TFIDFScorer;
        blockNorms = bm25 != null || tfidf != null ? directNorms as NormsAhead.Dense : null;
    }

    /// <summary>
    /// Construct a <see cref="TermScorer"/> that will use impacts to skip blocks of non-competitive
    /// documents.
    /// </summary>
    public TermScorer(ImpactsEnum impactsEnum, Similarity.SimScorer scorer, NumericDocValues norms, bool topLevelScoringClause)
    {
        postingsEnum = impactsEnum;
        maxScoreCache = new MaxScoreCache(impactsEnum, scorer);
        if (topLevelScoringClause)
        {
            impactsDisi = new ImpactsDISI(impactsEnum, maxScoreCache);
            iterator = impactsDisi;
        }
        else
        {
            impactsDisi = null;
            iterator = impactsEnum;
        }

        this.scorer = scorer;
        this.norms = norms;
        this.bulkScorer = scorer.AsBulkSimScorer();
        (directPostings, directNorms, rawTable, normTable) = FindDirectWay(postingsEnum, scorer, norms);
        bm25 = scorer as BM25Similarity.BM25Scorer;
        tfidf = scorer as TFIDFSimilarity.TFIDFScorer;
        blockNorms = bm25 != null || tfidf != null ? directNorms as NormsAhead.Dense : null;
    }

    private static (Lucene104PostingsReader.BlockPostingsEnum, NormsAhead, float[], float[]) FindDirectWay(PostingsEnum postingsEnum, Similarity.SimScorer scorer, NumericDocValues norms)
    {
        NormsAhead ahead = norms?.GetNormsAhead();
        if (postingsEnum is not Lucene104PostingsReader.BlockPostingsEnum postings || norms != null && ahead == null)
        {
            return (null, null, null, null);
        }

        return scorer is TFIDFSimilarity.TFIDFScorer factors ? (postings, ahead, factors.rawTable, factors.normTable) : (postings, ahead, [], []);
    }

    public override int DocID => postingsEnum.DocID;

    /// <summary>
    /// Returns term frequency in the current document.
    /// </summary>
    public int Freq => postingsEnum.Freq;

    public override DocIdSetIterator GetIterator()
    {
        return iterator;
    }

    public override float Score()
    {
        // HotSpot makes a few instructions of all the calls in ScoreSlowly(), .NET at best guards each. So the usual classes are asked directly. What
        // they cannot answer at once is left to a method that is called last: so this one has nothing to save on the stack.
        NormsAhead ahead = directNorms;
        if (ahead != null)
        {
            int freq = directPostings.DecodedFreq;
            if (freq != 0 && ahead.TryGet(directPostings.DocID, out byte norm))
            {
                return Score(freq, norm);
            }
        }

        return ScoreSlowly();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private float Score(int freq, byte norm)
    {
        float[] raws = rawTable;
        if ((uint)freq < (uint)raws.Length)
        {
            return raws[freq] * Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(normTable), (int)norm);
        }

        return scorer.Score(freq, norm);
    }

    private float ScoreSlowly()
    {
        if (directPostings != null)
        {
            return Score(directPostings.Freq, directNorms == null ? (byte)1 : directNorms.Get(directPostings.DocID));
        }

        var postingsEnum = this.postingsEnum;
        var norms = this.norms;
        long norm = 1L;
        if (norms != null && norms.AdvanceExact(postingsEnum.DocID))
        {
            norm = norms.LongValue;
        }

        return scorer.Score(postingsEnum.Freq, norm);
    }

    public override float SmoothingScore(int docId)
    {
        long norm = 1L;
        if (norms != null && norms.AdvanceExact(docId))
        {
            norm = norms.LongValue;
        }

        return scorer.Score(0, norm);
    }

    public override int AdvanceShallow(int target)
    {
        return maxScoreCache.AdvanceShallow(target);
    }

    public override float GetMaxScore(int upTo)
    {
        return maxScoreCache.GetMaxScore(upTo);
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        if (impactsDisi != null)
        {
            impactsDisi.SetMinCompetitiveScore(minScore);
        }
    }

    public override void NextDocsAndScores(int upTo, IBits liveDocs, DocAndFloatFeatureBuffer buffer)
    {
        for (; ; )
        {
            if (impactsDisi != null)
            {
                impactsDisi.EnsureCompetitive();
            }

            postingsEnum.NextPostings(upTo, buffer);
            if (liveDocs != null && buffer.Size != 0)
            {
                // An empty return value indicates that there are no more docs before upTo. We may be
                // unlucky, and there are docs left, but all docs from the current batch happen to be marked
                // as deleted. So we need to iterate until we find a batch that has at least one non-deleted
                // doc.
                buffer.Apply(liveDocs);
                if (buffer.Size == 0)
                {
                    continue;
                }
            }

            break;
        }

        int size = buffer.Size;
        if (blockNorms != null)
        {
            ScoreBlock(buffer.Docs.AsSpan(0, size), buffer.Features.AsSpan(0, size));
            return;
        }

        if (normValues.Length < size)
        {
            normValues = new long[ArrayUtil.Oversize(size, sizeof(long))];
            if (norms == null)
            {
                Arrays.Fill(normValues, 1L);
            }
        }

        if (norms != null)
        {
            norms.LongValues(size, buffer.Docs, normValues, 1L);
        }

        bulkScorer.Score(buffer.Size, buffer.Features, normValues, buffer.Features);
    }

    /// <summary>
    /// Turns the frequencies of these documents into their scores. Java collects the norms as numbers of 64 bits first, then their factors.
    /// </summary>
    private void ScoreBlock(ReadOnlySpan<int> docs, Span<float> freqs)
    {
        if (factors.Length < docs.Length)
        {
            factors = new float[ArrayUtil.Oversize(docs.Length, sizeof(float))];
        }

        Span<float> ofNorms = factors.AsSpan(0, docs.Length);
        if (bm25 != null)
        {
            blockNorms.Look(docs, bm25.NormInverses, ofNorms);
            bm25.Score(freqs, ofNorms);
        }
        else
        {
            blockNorms.Look(docs, tfidf.normTable, ofNorms);
            tfidf.Score(freqs, ofNorms);
        }
    }

    /// <summary>
    /// Whether this scores what <c>iterator</c> stands on, and can add its scores to those of many documents at once.
    /// </summary>
    internal bool CanAddScores(DocIdSetIterator iterator)
    {
        return blockNorms != null && ReferenceEquals(iterator, directPostings);
    }

    /// <summary>
    /// Adds the score to each document of the buffer that has the word, and takes the others out if it is required. Java advances to each document and
    /// asks for its score.
    /// </summary>
    internal void AddScores(DocAndScoreAccBuffer buffer, bool required)
    {
        int size = buffer.Size;
        if (places.Length < size)
        {
            places = new int[ArrayUtil.Oversize(size, sizeof(int))];
            freqs = new int[places.Length];
            docs = new int[places.Length];
            scores = new float[places.Length];
        }

        int found = directPostings.Intersect(buffer.Docs, size, places, freqs);
        ReadOnlySpan<int> places_ = places.AsSpan(0, found);
        Span<int> matches = docs.AsSpan(0, found);
        Span<float> added = scores.AsSpan(0, found);
        for (int i = 0; i < places_.Length; i++)
        {
            matches[i] = buffer.Docs[places_[i]];
            added[i] = freqs[i];
        }

        ScoreBlock(matches, added);
        double[] sums = buffer.Scores;
        if (required)
        {
            for (int i = 0; i < places_.Length; i++)
            {
                buffer.Docs[i] = matches[i];
                sums[i] = sums[places_[i]] + added[i];
            }

            buffer.Size = found;
        }
        else
        {
            for (int i = 0; i < places_.Length; i++)
            {
                sums[places_[i]] += added[i];
            }
        }
    }
}
