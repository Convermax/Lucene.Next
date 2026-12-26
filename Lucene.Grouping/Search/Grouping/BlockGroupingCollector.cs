using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Grouping;

// TODO: this sentence is too long for the class summary.
/// <summary>
/// <para>
/// BlockGroupingCollector performs grouping with a single pass collector, as long as you are
/// grouping by a doc block field, ie all documents sharing a given group value were indexed as a doc
/// block using the atomic <see cref="IndexWriter.AddDocuments">IndexWriter.addDocuments()</see> or <see cref="IndexWriter.UpdateDocuments(Term, IEnumerable{IEnumerable{IIndexableField}})">IndexWriter.updateDocuments()</see> API.
/// </para>
/// <para>
/// This results in faster performance (~25% faster QPS) than the two-pass grouping collectors,
/// with the tradeoff being that the documents in each group must always be indexed as a block. This
/// collector also fills in TopGroups.totalGroupCount without requiring the separate <see cref="Lucene.Search.Grouping.AllGroupsCollector{T}"/>. However, this collector does not fill in
/// the groupValue of each group; this field will always be null.
/// </para>
/// <para>
/// <b>NOTE</b>: this collector makes no effort to verify the docs were in fact indexed as a
/// block, so it's up to you to ensure this was the case.
/// </para>
/// <para>
/// See <see cref="Lucene.Search.Grouping"/> for more details including a full code example.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BlockGroupingCollector : SimpleCollector, ILeafCollector
{
    private int[] pendingSubDocs;
    private float[] pendingSubScores;
    private int subDocUpto;

    private readonly Sort groupSort;
    private readonly int topNGroups;
    private readonly Weight lastDocPerGroup;

    // TODO: specialize into 2 classes, static "create" method:
    private readonly bool needsScores;

    private readonly FieldComparator[] comparators;
    private readonly ILeafFieldComparator[] leafComparators;
    private readonly int[] reversed;
    private readonly int compIDXEnd;
    private int bottomSlot;
    private bool queueFull;
    private LeafReaderContext currentReaderContext;

    private int topGroupDoc;
    private int totalHitCount;
    private int totalGroupCount;
    private int docBase;
    private int groupEndDocID;
    private DocIdSetIterator lastDocPerGroupBits;
    private Scorable scorer;
    private readonly PriorityQueue<OneGroup> groupQueue;
    private bool groupCompetes;

    private sealed class OneGroup
    {
        internal LeafReaderContext readerContext;
        // int groupOrd;
        internal int topGroupDoc;
        internal int[] docs;
        internal float[] scores;
        internal int count;
        internal int comparatorSlot;
    }

    private PriorityQueue<OneGroup> CreateGroupQueue(int size)
    {
        // Sorts by groupSort
        return PriorityQueue.UsingComparator(size, Comparer<OneGroup>.Create((group1, group2) =>
        {
            if (Asserts.Enabled && !(group1 != group2))
                throw new InvalidOperationException("group1!=group2");
            if (Asserts.Enabled && !(group1.comparatorSlot != group2.comparatorSlot))
                throw new InvalidOperationException("group1.comparatorSlot!=group2.comparatorSlot");
            int numComparators = comparators.Length;
            for (int compIDX = 0; compIDX < numComparators; compIDX++)
            {
                int c = reversed[compIDX] * comparators[compIDX].Compare(group2.comparatorSlot, group1.comparatorSlot);
                if (c != 0)
                {
                    // Short circuit
                    return c;
                }
            }

            // Break ties by docID; lower docID is always sorted first
            return group2.topGroupDoc.CompareTo(group1.topGroupDoc);
        }));
    }

    // Called when we transition to another group; if the
    // group is competitive we insert into the group queue
    private void ProcessGroup()
    {
        totalGroupCount++;
        // System.out.println("    processGroup ord=" + lastGroupOrd + " competes=" + groupCompetes + "
        // count=" + subDocUpto + " groupDoc=" + topGroupDoc);
        if (groupCompetes)
        {
            if (!queueFull)
            {
                // Startup transient: always add a new OneGroup
                OneGroup og = new OneGroup();
                og.count = subDocUpto;
                og.topGroupDoc = docBase + topGroupDoc;
                og.docs = pendingSubDocs;
                pendingSubDocs = new int[10];
                if (needsScores)
                {
                    og.scores = pendingSubScores;
                    pendingSubScores = new float[10];
                }

                og.readerContext = currentReaderContext;
                // og.groupOrd = lastGroupOrd;
                og.comparatorSlot = bottomSlot;
                OneGroup bottomGroup = groupQueue.Add(og);
                // System.out.println("      ADD group=" + getGroupString(lastGroupOrd) + " newBottom=" +
                // getGroupString(bottomGroup.groupOrd));
                queueFull = groupQueue.Count == topNGroups;
                if (queueFull)
                {
                    // Queue just became full; now set the real bottom
                    // in the comparators:
                    bottomSlot = bottomGroup.comparatorSlot;
                    // System.out.println("    set bottom=" + bottomSlot);
                    for (int i = 0; i < comparators.Length; i++)
                    {
                        leafComparators[i].SetBottom(bottomSlot);
                    }
                    // System.out.println("     QUEUE FULL");
                }
                else
                {
                    // Queue not full yet -- just advance bottomSlot:
                    bottomSlot = groupQueue.Count;
                }
            }
            else
            {
                // Replace bottom element in PQ and then updateTop
                OneGroup og = groupQueue.Top;
                if (Asserts.Enabled && !(og != null))
                    throw new InvalidOperationException("og!=null");
                og.count = subDocUpto;
                og.topGroupDoc = docBase + topGroupDoc;
                // Swap pending docs
                int[] savDocs = og.docs;
                og.docs = pendingSubDocs;
                pendingSubDocs = savDocs;
                if (needsScores)
                {
                    // Swap pending scores
                    float[] savScores = og.scores;
                    og.scores = pendingSubScores;
                    pendingSubScores = savScores;
                }

                og.readerContext = currentReaderContext;
                // og.groupOrd = lastGroupOrd;
                bottomSlot = groupQueue.UpdateTop().comparatorSlot;

                // System.out.println("    set bottom=" + bottomSlot);
                for (int i = 0; i < comparators.Length; i++)
                {
                    leafComparators[i].SetBottom(bottomSlot);
                }
            }
        }

        subDocUpto = 0;
    }

    /// <summary>
    /// Create the single pass collector.
    /// </summary>
    /// <param name="groupSort">The <see cref="Sort"/> used to sort the groups. The top sorted document within each
    ///     group according to groupSort, determines how that group sorts against other groups. This
    ///     must be non-null, ie, if you want to groupSort by relevance use Sort.RELEVANCE.</param>
    /// <param name="topNGroups">How many top groups to keep.</param>
    /// <param name="needsScores">true if the collected documents require scores, either because relevance is
    ///     included in the withinGroupSort or because you plan to pass true for either getSscores or
    ///     getMaxScores to <see cref="GetTopGroups"/></param>
    /// <param name="lastDocPerGroup">a <see cref="Weight"/> that marks the last document in each group.</param>
    public BlockGroupingCollector(Sort groupSort, int topNGroups, bool needsScores, Weight lastDocPerGroup)
    {
        if (topNGroups < 1)
        {
            throw new ArgumentException("topNGroups must be >= 1 (got " + topNGroups + ")");
        }

        groupQueue = CreateGroupQueue(topNGroups);
        pendingSubDocs = new int[10];
        if (needsScores)
        {
            pendingSubScores = new float[10];
        }

        this.needsScores = needsScores;
        this.lastDocPerGroup = lastDocPerGroup;

        this.groupSort = groupSort;

        this.topNGroups = topNGroups;
        SortField[] sortFields = groupSort.GetSort();
        comparators = new FieldComparator[sortFields.Length];
        leafComparators = new ILeafFieldComparator[sortFields.Length];
        compIDXEnd = comparators.Length - 1;
        reversed = new int[sortFields.Length];
        for (int i = 0; i < sortFields.Length; i++)
        {
            SortField sortField = sortFields[i];
            comparators[i] = sortField.GetComparator(topNGroups, Pruning.None);
            reversed[i] = sortField.Reverse ? -1 : 1;
        }
    }

    // TODO: maybe allow no sort on retrieving groups?  app
    // may want to simply process docs in the group itself?
    // typically they will be presented as a "single" result
    // in the UI?

    /// <summary>
    /// <para>
    /// Returns the grouped results. Returns null if the number of groups collected is &lt;=
    /// groupOffset.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: This collector is unable to compute the groupValue per group so it will always
    /// be null. This is normally not a problem, as you can obtain the value just like you obtain other
    /// values for each matching document (eg, via stored fields, via DocValues, etc.)
    /// </para>
    /// </summary>
    /// <param name="withinGroupSort">The <see cref="Sort"/> used to sort documents within each group.</param>
    /// <param name="groupOffset">Which group to start from</param>
    /// <param name="withinGroupOffset">Which document to start from within each group</param>
    /// <param name="maxDocsPerGroup">How many top documents to keep within each group.</param>
    public virtual TopGroups<object> GetTopGroups(Sort withinGroupSort, int groupOffset, int withinGroupOffset, int maxDocsPerGroup)
    {
        // if (queueFull) {
        // System.out.println("getTopGroups groupOffset=" + groupOffset + " topNGroups=" + topNGroups);
        // }
        if (groupOffset >= groupQueue.Count)
        {
            return null;
        }

        int totalGroupedHitCount = 0;
        ScoreHolder fakeScorer = new ScoreHolder();

        float maxScore = float.Epsilon;
        bool groupSortByRelevance = groupSort.Equals(Sort.Relevance);
        GroupDocs<object>[] groups = new GroupDocs<object>[groupQueue.Count - groupOffset];
        for (int downTo = groupQueue.Count - groupOffset - 1; downTo >= 0; downTo--)
        {
            OneGroup og = groupQueue.Pop();

            // At this point we hold all docs w/ in each group,
            // unsorted; we now sort them:
            ICollector collector;
            Func<int, int, TopDocs> getTopDocs;
            bool withinGroupSortByRelevance = withinGroupSort.Equals(Sort.Relevance);
            if (withinGroupSortByRelevance)
            {
                // Sort by score
                if (!needsScores)
                {
                    throw new ArgumentException("cannot sort by relevance within group: needsScores=false");
                }

                TopScoreDocCollector scoreCollector = new TopScoreDocCollectorManager(maxDocsPerGroup, null, int.MaxValue).NewCollector();
                collector = scoreCollector;
                getTopDocs = scoreCollector.GetTopDocs;
            }
            else
            {
                // Sort by fields
                TopFieldCollector fieldCollector = new TopFieldCollectorManager(withinGroupSort, maxDocsPerGroup, null, int.MaxValue).NewCollector(); // TODO: disable exact counts?
                collector = fieldCollector;
                getTopDocs = fieldCollector.GetTopDocs;
            }

            float groupMaxScore = needsScores ? float.NegativeInfinity : float.NaN;
            ILeafCollector leafCollector = collector.GetLeafCollector(og.readerContext);
            leafCollector.SetScorer(fakeScorer);
            for (int docIDX = 0; docIDX < og.count; docIDX++)
            {
                int doc = og.docs[docIDX];
                if (needsScores)
                {
                    fakeScorer.score = og.scores[docIDX];
                    if (!withinGroupSortByRelevance)
                    {
                        groupMaxScore = Math.Max(groupMaxScore, fakeScorer.score);
                    }
                }

                leafCollector.Collect(doc);
            }

            totalGroupedHitCount += og.count;
            object[] groupSortValues = new object[comparators.Length];
            for (int sortFieldIDX = 0; sortFieldIDX < comparators.Length; sortFieldIDX++)
            {
                groupSortValues[sortFieldIDX] = comparators[sortFieldIDX].GetObjectValue(og.comparatorSlot);
            }

            TopDocs topDocs = getTopDocs(withinGroupOffset, maxDocsPerGroup);
            if (withinGroupSortByRelevance && topDocs.ScoreDocs.Length > 0)
            {
                groupMaxScore = topDocs.ScoreDocs[0].Score;
            }

            // TODO: we could aggregate scores across children
            // by Sum/Avg instead of passing NaN:
            groups[downTo] = new GroupDocs<object>(float.NaN, groupMaxScore, new TotalHits(og.count, TotalHitsRelation.EqualTo), topDocs.ScoreDocs, null, groupSortValues);
            if (!groupSortByRelevance)
            {
                maxScore = Math.Max(maxScore, groupMaxScore);
            }
        }

        if (groupSortByRelevance)
        {
            maxScore = groups[0].MaxScore;
        }

        /*
        while (groupQueue.size() != 0) {
        final OneGroup og = groupQueue.pop();
        //System.out.println("  leftover: og ord=" + og.groupOrd + " count=" + og.count);
        totalGroupedHitCount += og.count;
        }
        */

        return new TopGroups<object>(new TopGroups<object>(groupSort.GetSort(), withinGroupSort.GetSort(), totalHitCount, totalGroupedHitCount, groups, maxScore), totalGroupCount);
    }

    public override void SetScorer(Scorable scorer)
    {
        this.scorer = scorer;
        foreach (ILeafFieldComparator comparator in leafComparators)
        {
            comparator.SetScorer(scorer);
        }
    }

    public override void Collect(int doc)
    {
        // System.out.println("C " + doc);
        if (doc > groupEndDocID)
        {
            // Group changed
            if (subDocUpto != 0)
            {
                ProcessGroup();
            }

            groupEndDocID = lastDocPerGroupBits.Advance(doc);
            // System.out.println("  adv " + groupEndDocID + " " + lastDocPerGroupBits);
            subDocUpto = 0;
            groupCompetes = !queueFull;
        }

        totalHitCount++;

        // Always cache doc/score within this group:
        if (subDocUpto == pendingSubDocs.Length)
        {
            pendingSubDocs = ArrayUtil.Grow(pendingSubDocs);
        }

        pendingSubDocs[subDocUpto] = doc;
        if (needsScores)
        {
            if (subDocUpto == pendingSubScores.Length)
            {
                pendingSubScores = ArrayUtil.Grow(pendingSubScores);
            }

            pendingSubScores[subDocUpto] = scorer.Score();
        }

        subDocUpto++;

        if (groupCompetes)
        {
            if (subDocUpto == 1)
            {
                if (Asserts.Enabled && !(!queueFull))
                    throw new InvalidOperationException("!queueFull");

                // System.out.println("    init copy to bottomSlot=" + bottomSlot);
                foreach (ILeafFieldComparator fc in leafComparators)
                {
                    fc.Copy(bottomSlot, doc);
                    fc.SetBottom(bottomSlot);
                }

                topGroupDoc = doc;
            }
            else
            {
                // Compare to bottomSlot
                for (int compIDX = 0; ; compIDX++)
                {
                    int c = reversed[compIDX] * leafComparators[compIDX].CompareBottom(doc);
                    if (c < 0)
                    {
                        // Definitely not competitive -- done
                        return;
                    }
                    else if (c > 0)
                    {
                        // Definitely competitive.
                        break;
                    }
                    else if (compIDX == compIDXEnd)
                    {
                        // Ties with bottom, except we know this docID is
                        // > docID in the queue (docs are visited in
                        // order), so not competitive:
                        return;
                    }
                }

                // System.out.println("       best w/in group!");
                foreach (ILeafFieldComparator fc in leafComparators)
                {
                    fc.Copy(bottomSlot, doc);
                    // Necessary because some comparators cache
                    // details of bottom slot; this forces them to
                    // re-cache:
                    fc.SetBottom(bottomSlot);
                }

                topGroupDoc = doc;
            }
        }
        else
        {
            // We're not sure this group will make it into the
            // queue yet
            for (int compIDX = 0; ; compIDX++)
            {
                int c = reversed[compIDX] * leafComparators[compIDX].CompareBottom(doc);
                if (c < 0)
                {
                    // Definitely not competitive -- done
                    // System.out.println("    doc doesn't compete w/ top groups");
                    return;
                }
                else if (c > 0)
                {
                    // Definitely competitive.
                    break;
                }
                else if (compIDX == compIDXEnd)
                {
                    // Ties with bottom, except we know this docID is
                    // > docID in the queue (docs are visited in
                    // order), so not competitive:
                    // System.out.println("    doc doesn't compete w/ top groups");
                    return;
                }
            }

            groupCompetes = true;
            foreach (ILeafFieldComparator fc in leafComparators)
            {
                fc.Copy(bottomSlot, doc);
                // Necessary because some comparators cache
                // details of bottom slot; this forces them to
                // re-cache:
                fc.SetBottom(bottomSlot);
            }

            topGroupDoc = doc;
            // System.out.println("        doc competes w/ top groups");
        }
    }

    protected override void DoSetNextReader(LeafReaderContext readerContext)
    {
        subDocUpto = 0;
        docBase = readerContext.DocBase;
        // System.out.println("setNextReader base=" + docBase + " r=" + readerContext.reader);
        Scorer s = lastDocPerGroup.GetScorer(readerContext);
        if (s == null)
        {
            lastDocPerGroupBits = null;
        }
        else
        {
            lastDocPerGroupBits = s.GetIterator();
        }

        groupEndDocID = -1;

        currentReaderContext = readerContext;
        for (int i = 0; i < comparators.Length; i++)
        {
            leafComparators[i] = comparators[i].GetLeafComparator(readerContext);
        }
    }

    public virtual void Finish()
    {
        if (subDocUpto != 0)
        {
            ProcessGroup();
        }
    }

    public override ScoreMode ScoreMode => needsScores ? ScoreMode.Complete : ScoreMode.CompleteNoScores;

    private class ScoreHolder : Scorable
    {
        internal float score;

        public override float Score()
        {
            return score;
        }
    }
}
