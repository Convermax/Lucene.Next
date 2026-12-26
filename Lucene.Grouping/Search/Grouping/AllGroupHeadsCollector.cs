using Lucene.Index;

namespace Lucene.Search.Grouping;

/// <summary>
/// <para>
/// This collector specializes in collecting the most relevant document (group head) for each group
/// that matches the query.
/// </para>
/// <para>
/// Clients should create new collectors by calling <see cref="NewCollector(GroupSelector{T}, Sort)"/>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class AllGroupHeadsCollector<T> : SimpleCollector
{
    private readonly GroupSelector<T> groupSelector;
    protected readonly Sort sort;

    protected readonly int[] reversed;
    protected readonly int compIDXEnd;

    private readonly Dictionary<NullableKey<T>, GroupHead> heads = new Dictionary<NullableKey<T>, GroupHead>();

    protected LeafReaderContext context;
    protected Scorable scorer;

    /// <summary>
    /// Create a new AllGroupHeadsCollector based on the type of within-group Sort required
    /// </summary>
    /// <param name="selector">a GroupSelector to define the groups</param>
    /// <param name="sort">the within-group sort to use to choose the group head document</param>
    public static AllGroupHeadsCollector<T> NewCollector(GroupSelector<T> selector, Sort sort)
    {
        if (sort.Equals(Sort.Relevance))
        {
            return new ScoringGroupHeadsCollector(selector, sort);
        }

        return new SortingGroupHeadsCollector(selector, sort);
    }

    private AllGroupHeadsCollector(GroupSelector<T> selector, Sort sort)
    {
        this.groupSelector = selector;
        this.sort = sort;
        this.reversed = new int[sort.GetSort().Length];
        SortField[] sortFields = sort.GetSort();
        for (int i = 0; i < sortFields.Length; i++)
        {
            reversed[i] = sortFields[i].Reverse ? -1 : 1;
        }

        this.compIDXEnd = this.reversed.Length - 1;
    }

    /// <summary>
    /// Returns the collected group heads. Subsequent calls should return the same group heads.
    /// </summary>
    /// <returns>the collected group heads</returns>
    protected internal virtual ICollection<GroupHead> CollectedGroupHeads => heads.Values();

    public override void Collect(int doc)
    {
        groupSelector.AdvanceTo(doc);
        T groupValue = groupSelector.CurrentValue();
        if (!heads.TryGetValue(groupValue, out GroupHead groupHead))
        {
            groupValue = groupSelector.CopyValue();
            heads[groupValue] = NewGroupHead(doc, groupValue, context, scorer);
            return;
        }
        // Ok now we need to check if the current doc is more relevant than top doc for this group
        for (int compIDX = 0; ; compIDX++)
        {
            int c = reversed[compIDX] * groupHead.Compare(compIDX, doc);
            if (c < 0)
            {
                // Definitely not competitive. So don't even bother to continue
                return;
            }
            else if (c > 0)
            {
                // Definitely competitive.
                break;
            }
            else if (compIDX == compIDXEnd)
            {
                // Here c=0. If we're at the last comparator, this doc is not
                // competitive, since docs are visited in doc Id order, which means
                // this doc cannot compete with any other document in the queue.
                return;
            }
        }

        groupHead.UpdateDocHead(doc);
    }

    public override ScoreMode ScoreMode => sort.NeedsScores ? ScoreMode.Complete : ScoreMode.CompleteNoScores;

    protected override void DoSetNextReader(LeafReaderContext context)
    {
        groupSelector.SetNextReader(context);
        this.context = context;
        foreach (GroupHead head in heads.Values())
        {
            head.SetNextReader(context);
        }
    }

    public override void SetScorer(Scorable scorer)
    {
        this.scorer = scorer;
        groupSelector.SetScorer(scorer);
        foreach (GroupHead head in heads.Values())
        {
            head.SetScorer(scorer);
        }
    }

    /// <summary>
    /// Create a new GroupHead for the given group value, initialized with a doc, context and scorer
    /// </summary>
    protected abstract GroupHead NewGroupHead(int doc, T value, LeafReaderContext context, Scorable scorer);

    /// <summary>
    /// <para>
    /// Represents a group head. A group head is the most relevant document for a particular group. The
    /// relevancy is based is usually based on the sort.
    /// </para>
    /// <para>
    /// The group head contains a group value with its associated most relevant document id.
    /// </para>
    /// </summary>
    public abstract class GroupHead
    {
        public readonly T GroupValue;
        public int Doc;

        protected int docBase;

        /// <summary>
        /// Create a new GroupHead for the given value
        /// </summary>
        protected GroupHead(T groupValue, int doc, int docBase)
        {
            this.GroupValue = groupValue;
            this.Doc = doc + docBase;
            this.docBase = docBase;
        }

        /// <summary>
        /// Called for each segment
        /// </summary>
        protected internal virtual void SetNextReader(LeafReaderContext ctx)
        {
            this.docBase = ctx.DocBase;
        }

        /// <summary>
        /// Called for each segment
        /// </summary>
        protected internal abstract void SetScorer(Scorable scorer);

        /// <summary>
        /// Compares the specified document for a specified comparator against the current most relevant
        /// document.
        /// </summary>
        /// <param name="compIDX">The comparator index of the specified comparator.</param>
        /// <param name="doc">The specified document.</param>
        /// <returns>-1 if the specified document wasn't competitive against the current most relevant
        ///     document, 1 if the specified document was competitive against the current most relevant
        ///     document. Otherwise 0.</returns>
        /// <exception cref="IOException">If I/O related errors occur</exception>
        protected internal abstract int Compare(int compIDX, int doc);

        /// <summary>
        /// Updates the current most relevant document with the specified document.
        /// </summary>
        /// <param name="doc">The specified document</param>
        /// <exception cref="IOException">If I/O related errors occur</exception>
        protected internal abstract void UpdateDocHead(int doc);

        /// <summary>
        /// Returns the sort values for this group head.
        /// </summary>
        /// <returns>the sort values, or null if not stored</returns>
        protected internal abstract object[] SortValues { get; }

        /// <summary>
        /// Returns the field comparators used to determine the group head ordering.
        /// </summary>
        /// <returns>the comparators, one per sort field</returns>
        protected internal abstract FieldComparator[] Comparators { get; }
    }

    /// <summary>
    /// General implementation using a <see cref="FieldComparator"/> to select the group head
    /// </summary>
    private class SortingGroupHeadsCollector : AllGroupHeadsCollector<T>
    {
        protected internal SortingGroupHeadsCollector(GroupSelector<T> selector, Sort sort) : base(selector, sort)
        {
        }

        protected override GroupHead NewGroupHead(int doc, T value, LeafReaderContext ctx, Scorable scorer)
        {
            return new SortingGroupHead(sort, value, doc, ctx, scorer);
        }
    }

    private class SortingGroupHead : GroupHead
    {
        internal readonly FieldComparator[] comparators;
        internal readonly ILeafFieldComparator[] leafComparators;
        internal readonly object[] sortValues;

        protected internal SortingGroupHead(Sort sort, T groupValue, int doc, LeafReaderContext context, Scorable scorer) : base(groupValue, doc, context.DocBase)
        {
            SortField[] sortFields = sort.GetSort();
            comparators = new FieldComparator[sortFields.Length];
            leafComparators = new ILeafFieldComparator[sortFields.Length];
            sortValues = new object[sortFields.Length];
            for (int i = 0; i < sortFields.Length; i++)
            {
                comparators[i] = sortFields[i].GetComparator(1, Pruning.None);
                leafComparators[i] = comparators[i].GetLeafComparator(context);
                leafComparators[i].SetScorer(scorer);
                leafComparators[i].Copy(0, doc);
                leafComparators[i].SetBottom(0);
                sortValues[i] = comparators[i].GetObjectValue(0);
            }
        }

        protected internal override void SetNextReader(LeafReaderContext ctx)
        {
            base.SetNextReader(ctx);
            for (int i = 0; i < comparators.Length; i++)
            {
                leafComparators[i] = comparators[i].GetLeafComparator(ctx);
            }
        }

        protected internal override void SetScorer(Scorable scorer)
        {
            foreach (ILeafFieldComparator c in leafComparators)
            {
                c.SetScorer(scorer);
            }
        }

        protected internal override int Compare(int compIDX, int doc)
        {
            return leafComparators[compIDX].CompareBottom(doc);
        }

        protected internal override void UpdateDocHead(int doc)
        {
            for (int i = 0; i < leafComparators.Length; i++)
            {
                leafComparators[i].Copy(0, doc);
                leafComparators[i].SetBottom(0);
                sortValues[i] = comparators[i].GetObjectValue(0);
            }

            this.Doc = doc + docBase;
        }

        protected internal override object[] SortValues => sortValues;

        protected internal override FieldComparator[] Comparators => comparators;
    }

    /// <summary>
    /// Specialized implementation for sorting by score
    /// </summary>
    private class ScoringGroupHeadsCollector : AllGroupHeadsCollector<T>
    {
        protected internal ScoringGroupHeadsCollector(GroupSelector<T> selector, Sort sort) : base(selector, sort)
        {
        }

        protected override GroupHead NewGroupHead(int doc, T value, LeafReaderContext context, Scorable scorer)
        {
            return new ScoringGroupHead(scorer, value, doc, context.DocBase);
        }
    }

    private class ScoringGroupHead : GroupHead
    {
        private Scorable scorer;
        private float topScore;
        private readonly object[] sortValues;

        protected internal ScoringGroupHead(Scorable scorer, T groupValue, int doc, int docBase) : base(groupValue, doc, docBase)
        {
            this.scorer = scorer;
            this.topScore = scorer.Score();
            this.sortValues = new object[] { topScore };
        }

        protected internal override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        protected internal override int Compare(int compIDX, int doc)
        {
            if (Asserts.Enabled && !(compIDX == 0))
                throw new InvalidOperationException("compIDX==0");
            float score = scorer.Score();
            int c = FloatUtils.Compare(score, topScore);
            if (c > 0)
            {
                topScore = score;
            }

            return c;
        }

        protected internal override void UpdateDocHead(int doc)
        {
            this.Doc = doc + docBase;
            sortValues[0] = topScore;
        }

        protected internal override object[] SortValues => sortValues;

        protected internal override FieldComparator[] Comparators => null;
    }
}
