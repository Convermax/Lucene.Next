using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Grouping;

/// <summary>
/// <para>
/// A <see cref="ICollectorManager{T1, T2}"/> implementation for <see cref="AllGroupHeadsCollector{T}"/> that collects the
/// most relevant document (group head) for each group across multiple segments and merges the
/// per-segment results into a single <see cref="GroupHeadsResult"/>.
/// </para>
/// <para>
/// Example usage:
/// </para>
/// <code>
/// IndexSearcher searcher = ...; // your IndexSearcher
/// AllGroupHeadsCollectorManager&lt;BytesRef&gt; manager =
///     new AllGroupHeadsCollectorManager&lt;&gt;(
///         () -&gt; new TermGroupSelector("category"), Sort.RELEVANCE);
/// GroupHeadsResult result = searcher.search(new MatchAllDocsQuery(), manager);
/// Bits groupHeadsBits = result.retrieveGroupHeads(searcher.getIndexReader().maxDoc());
/// </code>
/// </summary>
/// <typeparam name="T">the type of the group value</typeparam>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class AllGroupHeadsCollectorManager<T> : ICollectorManager<AllGroupHeadsCollector<T>, AllGroupHeadsCollectorManager<T>.GroupHeadsResult>
{
    /// <summary>
    /// Holds the merged group heads and provides access as an <c>int[]</c> or <see cref="IBits"/>.
    /// </summary>
    public class GroupHeadsResult
    {
        private readonly int[] groupHeads;

        internal GroupHeadsResult(int[] groupHeads)
        {
            this.groupHeads = groupHeads;
        }

        /// <summary>
        /// Returns the group head document IDs as an array.
        /// </summary>
        public virtual int[] RetrieveGroupHeads()
        {
            return groupHeads;
        }

        /// <summary>
        /// Returns the group head document IDs as a <see cref="IBits"/> set of size <c>maxDoc</c>, suitable
        /// for use as a filter.
        /// </summary>
        /// <param name="maxDoc">The maxDoc of the top level <see cref="IndexReader"/>.</param>
        public virtual IBits RetrieveGroupHeads(int maxDoc)
        {
            FixedBitSet result = new FixedBitSet(maxDoc);
            foreach (int docId in groupHeads)
            {
                result.Set(docId);
            }

            return result;
        }
    }

    private sealed class GroupHeadWithValues
    {
        internal int doc;
        internal readonly object[] sortValues;

        internal GroupHeadWithValues(int doc, object[] sortValues)
        {
            this.doc = doc;
            this.sortValues = sortValues;
        }
    }

    private readonly Func<GroupSelector<T>> groupSelectorFactory;
    private readonly Sort sortWithinGroup;

    /// <summary>
    /// Creates a new AllGroupHeadsCollectorManager.
    /// </summary>
    /// <param name="groupSelectorFactory">factory to create group selectors for each collector</param>
    /// <param name="sortWithinGroup">the sort to use within each group to determine the group head</param>
    public AllGroupHeadsCollectorManager(Func<GroupSelector<T>> groupSelectorFactory, Sort sortWithinGroup)
    {
        this.groupSelectorFactory = groupSelectorFactory;
        this.sortWithinGroup = sortWithinGroup;
    }

    public virtual AllGroupHeadsCollector<T> NewCollector()
    {
        return AllGroupHeadsCollector<T>.NewCollector(groupSelectorFactory(), sortWithinGroup);
    }

    public virtual GroupHeadsResult Reduce(ICollection<AllGroupHeadsCollector<T>> collectors)
    {
        Dictionary<NullableKey<T>, GroupHeadWithValues> mergedHeads = new Dictionary<NullableKey<T>, GroupHeadWithValues>();
        SortField[] sortFields = sortWithinGroup.GetSort();

        foreach (AllGroupHeadsCollector<T> collector in collectors)
        {
            MergeCollectorHeads(collector, mergedHeads, sortFields);
        }

        return new GroupHeadsResult(mergedHeads.Values().Stream().MapToInt(h => h.doc).ToArray());
    }

    private void MergeCollectorHeads(AllGroupHeadsCollector<T> collector, Dictionary<NullableKey<T>, GroupHeadWithValues> mergedHeads, SortField[] sortFields)
    {
        foreach (AllGroupHeadsCollector<T>.GroupHead head in collector.CollectedGroupHeads)
        {
            object[] sortValues = head.SortValues;
            mergedHeads.TryGetValue(head.GroupValue, out GroupHeadWithValues existing);
            if (existing == null || IsCompetitive(head, sortValues, existing, sortFields))
            {
                mergedHeads[head.GroupValue] = new GroupHeadWithValues(head.Doc, sortValues);
            }
        }
    }

    private bool IsCompetitive(AllGroupHeadsCollector<T>.GroupHead head, object[] sortValues, GroupHeadWithValues existing, SortField[] sortFields)
    {
        FieldComparator[] comparators = head.Comparators;
        int cmp;
        if (sortWithinGroup.Equals(Sort.Relevance))
        {
            cmp = FloatUtils.Compare((float)sortValues[0], (float)existing.sortValues[0]);
            return cmp > 0 || (cmp == 0 && head.Doc < existing.doc);
        }
        else
        {
            cmp = 0;
            for (int i = 0; i < sortFields.Length; i++)
            {
                int c = comparators[i].CompareValues(sortValues[i], existing.sortValues[i]);
                c = sortFields[i].Reverse ? -c : c;
                if (c != 0)
                {
                    cmp = c;
                    break;
                }
            }

            return cmp < 0 || (cmp == 0 && head.Doc < existing.doc);
        }
    }
}
