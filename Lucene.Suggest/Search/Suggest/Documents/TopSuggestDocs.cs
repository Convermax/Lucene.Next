using Lucene.Util;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <see cref="Lucene.Search.TopDocs"/> wrapper with an additional CharSequence key per <see cref="Lucene.Search.ScoreDoc"/>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class TopSuggestDocs : TopDocs
{
    /// <summary>
    /// Singleton for empty <see cref="TopSuggestDocs"/>
    /// </summary>
    public static readonly TopSuggestDocs Empty = new TopSuggestDocs(new TotalHits(0, TotalHitsRelation.EqualTo), new SuggestScoreDoc[0]);

    internal static readonly IComparer<SuggestScoreDoc> SuggestScoreDocComparator = Comparer<SuggestScoreDoc>.Create((a, b) =>
    {
        // compare score, then key (reversed), then docID (reversed)
        int cmp = FloatUtils.Compare(a.Score, b.Score);
        if (cmp != 0)
            return cmp;
        cmp = Lookup.CharsequenceComparator.Compare(b.Key, a.Key);
        if (cmp != 0)
            return cmp;
        return b.Doc.CompareTo(a.Doc);
    });

    /// <summary>
    /// <see cref="Lucene.Search.ScoreDoc"/> with an additional CharSequence key
    /// </summary>
    public class SuggestScoreDoc : ScoreDoc, IComparable<SuggestScoreDoc>
    {
        /// <summary>
        /// Matched completion key
        /// </summary>
        public readonly string Key;

        /// <summary>
        /// Context for the completion
        /// </summary>
        public readonly string Context;

        /// <summary>
        /// Creates a SuggestScoreDoc instance
        /// </summary>
        /// <param name="doc">document id (hit)</param>
        /// <param name="key">matched completion</param>
        /// <param name="score">weight of the matched completion</param>
        public SuggestScoreDoc(int doc, string key, string context, float score) : base(doc, score)
        {
            this.Key = key;
            this.Context = context;
        }

        public int CompareTo(SuggestScoreDoc o)
        {
            return Lookup.CharsequenceComparator.Compare(Key, o.Key);
        }

        public override bool Equals(object other)
        {
            if (other is SuggestScoreDoc ssd)
            {
                return Key.Equals(ssd.Key);
            }

            return false;
        }

        public override int GetHashCode()
        {
            return Key.GetHashCode();
        }

        public override string ToString()
        {
            return "key=" + Key + " doc=" + Doc + " score=" + JavaText.Format(Score) + " shardIndex=" + ShardIndex;
        }
    }

    /// <summary>
    /// <see cref="Lucene.Search.TopDocs"/> wrapper with <see cref="TopSuggestDocs.SuggestScoreDoc"/>
    /// instead of <see cref="Lucene.Search.ScoreDoc"/>
    /// </summary>
    public TopSuggestDocs(TotalHits totalHits, SuggestScoreDoc[] scoreDocs) : base(totalHits, scoreDocs)
    {
    }

    /// <summary>
    /// Returns <see cref="TopSuggestDocs.SuggestScoreDoc"/>s for this instance
    /// </summary>
    public virtual SuggestScoreDoc[] ScoreLookupDocs()
    {
        return (SuggestScoreDoc[])ScoreDocs;
    }

    /// <summary>
    /// <para>
    /// Returns a new TopSuggestDocs, containing topN results across the provided TopSuggestDocs,
    /// sorting by score. Each <see cref="TopSuggestDocs"/> instance must be sorted. Analogous to <see cref="Lucene.Search.TopDocs.Merge(int, Lucene.Search.TopDocs[])"/> for <see cref="TopSuggestDocs"/>
    /// </para>
    /// <para>
    /// NOTE: assumes every <c>shardHit</c> is already sorted by score
    /// </para>
    /// </summary>
    public static TopSuggestDocs Merge(int topN, TopSuggestDocs[] shardHits)
    {
        PriorityQueue<SuggestScoreDoc> priorityQueue = PriorityQueue.UsingComparator(topN, SuggestScoreDocComparator);
        foreach (TopSuggestDocs shardHit in shardHits)
        {
            foreach (SuggestScoreDoc scoreDoc in shardHit.ScoreLookupDocs())
            {
                if (scoreDoc == priorityQueue.InsertWithOverflow(scoreDoc))
                {
                    break;
                }
            }
        }

        SuggestScoreDoc[] topNResults = priorityQueue.DrainToArrayHighestFirst(size => new SuggestScoreDoc[size]);
        if (topNResults.Length > 0)
        {
            return new TopSuggestDocs(new TotalHits(topNResults.Length, TotalHitsRelation.EqualTo), topNResults);
        }
        else
        {
            return TopSuggestDocs.Empty;
        }
    }
}
