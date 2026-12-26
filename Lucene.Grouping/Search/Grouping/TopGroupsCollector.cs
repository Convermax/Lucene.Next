using Lucene.Util;

namespace Lucene.Search.Grouping;

/// <summary>
/// A second-pass collector that collects the TopDocs for each group, and returns them as a <see cref="TopGroups{T}"/> object
/// </summary>
/// <typeparam name="T">the type of the group value</typeparam>
public class TopGroupsCollector<T> : SecondPassGroupingCollector<T>
{
    private readonly Sort groupSort;
    private readonly Sort withinGroupSort;
    private readonly int maxDocsPerGroup;

    /// <summary>
    /// Create a new TopGroupsCollector
    /// </summary>
    /// <param name="groupSelector">the group selector used to define groups</param>
    /// <param name="groups">the groups to collect TopDocs for</param>
    /// <param name="groupSort">the order in which groups are returned</param>
    /// <param name="withinGroupSort">the order in which documents are sorted in each group</param>
    /// <param name="maxDocsPerGroup">the maximum number of docs to collect for each group</param>
    /// <param name="getMaxScores">if true, record the maximum score for each group</param>
    public TopGroupsCollector(GroupSelector<T> groupSelector, ICollection<SearchGroup<T>> groups, Sort groupSort, Sort withinGroupSort, int maxDocsPerGroup, bool getMaxScores) : base(groupSelector, groups, new TopDocsReducer(withinGroupSort, maxDocsPerGroup, getMaxScores))
    {
        this.groupSort = Objects.RequireNonNull(groupSort);
        this.withinGroupSort = Objects.RequireNonNull(withinGroupSort);
        this.maxDocsPerGroup = maxDocsPerGroup;
    }

    private class MaxScoreCollector : SimpleCollector
    {
        private Scorable scorer;
        private float maxScore = float.Epsilon;
        private bool collectedAnyHits = false;

        public MaxScoreCollector()
        {
        }

        public virtual float GetMaxScore()
        {
            return collectedAnyHits ? maxScore : float.NaN;
        }

        public override ScoreMode ScoreMode => ScoreMode.Complete;

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public override void Collect(int doc)
        {
            collectedAnyHits = true;
            maxScore = Math.Max(scorer.Score(), maxScore);
        }
    }

    private class TopDocsAndMaxScoreCollector : FilterCollector
    {
        internal readonly Func<TopDocs> getTopDocs;
        internal readonly Func<int, int, TopDocs> getTopDocsRange;
        internal readonly MaxScoreCollector maxScoreCollector;
        internal readonly bool sortedByScore;

        public TopDocsAndMaxScoreCollector(bool sortedByScore, ICollector topDocsCollector, Func<TopDocs> getTopDocs, Func<int, int, TopDocs> getTopDocsRange, MaxScoreCollector maxScoreCollector) : base(MultiCollector.Wrap(topDocsCollector, maxScoreCollector))
        {
            this.sortedByScore = sortedByScore;
            this.getTopDocs = getTopDocs;
            this.getTopDocsRange = getTopDocsRange;
            this.maxScoreCollector = maxScoreCollector;
        }
    }

    private class TopDocsReducer : GroupReducer<T, TopDocsAndMaxScoreCollector>
    {
        private readonly Func<TopDocsAndMaxScoreCollector> supplier;
        private readonly bool needsScores;

        internal TopDocsReducer(Sort withinGroupSort, int maxDocsPerGroup, bool getMaxScores)
        {
            this.needsScores = getMaxScores || withinGroupSort.NeedsScores;
            if (withinGroupSort == Sort.Relevance)
            {
                supplier = () =>
                {
                    TopScoreDocCollector topDocsCollector = new TopScoreDocCollectorManager(maxDocsPerGroup, null, int.MaxValue).NewCollector();
                    return new TopDocsAndMaxScoreCollector(true, topDocsCollector, () => topDocsCollector.GetTopDocs(), (start, howMany) => topDocsCollector.GetTopDocs(start, howMany), null);
                };
            }
            else
            {
                supplier = () =>
                {
                    TopFieldCollector topDocsCollector = new TopFieldCollectorManager(withinGroupSort, maxDocsPerGroup, null, int.MaxValue).NewCollector(); // TODO: disable exact counts?
                    MaxScoreCollector maxScoreCollector = getMaxScores ? new MaxScoreCollector() : null;
                    return new TopDocsAndMaxScoreCollector(false, topDocsCollector, () => topDocsCollector.GetTopDocs(), (start, howMany) => topDocsCollector.GetTopDocs(start, howMany), maxScoreCollector);
                };
            }
        }

        public override bool NeedsScores()
        {
            return needsScores;
        }

        protected override TopDocsAndMaxScoreCollector NewCollector()
        {
            return supplier();
        }
    }

    /// <summary>
    /// Get the TopGroups recorded by this collector
    /// </summary>
    /// <param name="withinGroupOffset">the offset within each group to start collecting documents</param>
    public virtual TopGroups<T> GetTopGroups(int withinGroupOffset)
    {
        GroupDocs<T>[] groupDocsResult = new GroupDocs<T>[groups.Count];

        int groupIDX = 0;
        float maxScore = float.Epsilon;
        foreach (SearchGroup<T> group in groups)
        {
            TopDocsAndMaxScoreCollector collector = ((TopDocsReducer)groupReducer).GetCollector(group.GroupValue);
            TopDocs topDocs;
            float groupMaxScore;
            if (collector.sortedByScore)
            {
                TopDocs allTopDocs = collector.getTopDocs();
                groupMaxScore = allTopDocs.ScoreDocs.Length == 0 ? float.NaN : allTopDocs.ScoreDocs[0].Score;
                if (allTopDocs.ScoreDocs.Length <= withinGroupOffset)
                {
                    topDocs = new TopDocs(allTopDocs.TotalHits, new ScoreDoc[0]);
                }
                else
                {
                    topDocs = new TopDocs(allTopDocs.TotalHits, ArrayUtil.CopyOfSubArray(allTopDocs.ScoreDocs, withinGroupOffset, Math.Min(allTopDocs.ScoreDocs.Length, withinGroupOffset + maxDocsPerGroup)));
                }
            }
            else
            {
                topDocs = collector.getTopDocsRange(withinGroupOffset, maxDocsPerGroup);
                if (collector.maxScoreCollector == null)
                {
                    groupMaxScore = float.NaN;
                }
                else
                {
                    groupMaxScore = collector.maxScoreCollector.GetMaxScore();
                }
            }

            groupDocsResult[groupIDX++] = new GroupDocs<T>(float.NaN, groupMaxScore, topDocs.TotalHits, topDocs.ScoreDocs, group.GroupValue, group.SortValues);
            maxScore = TopGroups<T>.NonNANmax(maxScore, groupMaxScore);
        }

        return new TopGroups<T>(groupSort.GetSort(), withinGroupSort.GetSort(), totalHitCount, totalGroupedHitCount, groupDocsResult, maxScore);
    }
}
