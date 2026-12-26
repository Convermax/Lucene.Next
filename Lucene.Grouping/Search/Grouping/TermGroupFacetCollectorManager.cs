using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;

namespace Lucene.Search.Grouping;

/// <summary>
/// <para>
/// A <see cref="ICollectorManager{T1, T2}"/> for computing grouped facet counts based on term DocValues.
/// </para>
/// <para>
/// For each facet value, the result counts the number of distinct group values that have at least
/// one document with that facet value. Groups spanning multiple search slices are counted exactly
/// once (cross-slice deduplication is handled in <see cref="Reduce"/>).
/// </para>
/// <para>
/// When <c>minCount</c> is <c>0</c>, zero-count facet terms are included in the result. Those
/// terms must be copied to <see cref="BytesRef"/> at <see cref="ILeafCollector.Finish()"/> time because <see cref="Reduce"/> no longer has access to per-segment DocValues. On a high-cardinality facet field this
/// can use substantially more memory than when <c>minCount &gt; 0</c>, which only materializes terms
/// that were actually collected.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class TermGroupFacetCollectorManager : ICollectorManager<TermGroupFacetCollectorManager.FacetCollector, GroupedFacetResult>
{
    private readonly string groupField;
    private readonly string facetField;
    private readonly bool facetFieldMultivalued;
    private readonly BytesRef facetPrefix;
    private readonly int size;
    private readonly int minCount;
    private readonly bool orderByCount;

    /// <summary>
    /// Creates a new TermGroupFacetCollectorManager.
    /// </summary>
    /// <param name="groupField">the group field</param>
    /// <param name="facetField">the facet field</param>
    /// <param name="facetFieldMultivalued">whether the facet field has multiple values per document</param>
    /// <param name="facetPrefix">only include facet entries with this prefix; may be null</param>
    /// <param name="size">the maximum number of facet entries to include in the result (offset + limit)</param>
    /// <param name="minCount">minimum count for a facet entry to be included. <c>0</c> includes zero-count
    ///     terms and materializes every in-range facet term (see class javadoc)</param>
    /// <param name="orderByCount">whether to sort facet entries by count descending (vs. lexicographic)</param>
    public TermGroupFacetCollectorManager(string groupField, string facetField, bool facetFieldMultivalued, BytesRef facetPrefix, int size, int minCount, bool orderByCount)
    {
        this.groupField = groupField;
        this.facetField = facetField;
        this.facetFieldMultivalued = facetFieldMultivalued;
        this.facetPrefix = facetPrefix;
        this.size = size;
        this.minCount = minCount;
        this.orderByCount = orderByCount;
    }

    public virtual FacetCollector NewCollector()
    {
        return new FacetCollector(groupField, facetField, facetFieldMultivalued, facetPrefix, minCount == 0);
    }

    public virtual GroupedFacetResult Reduce(ICollection<FacetCollector> collectors)
    {
        // Globally deduplicate (group, facet) pairs across all per-slice collectors.
        HashSet<FacetCollector.GroupFacetPair> globalPairs = new HashSet<FacetCollector.GroupFacetPair>();
        foreach (FacetCollector collector in collectors)
        {
            globalPairs.AddAll(collector.groupFacetPairs);
        }

        Dictionary<BytesRef, int> facetCounts = new Dictionary<BytesRef, int>();
        int totalCount = 0;
        int missingCount = 0;
        foreach (FacetCollector.GroupFacetPair pair in globalPairs)
        {
            if (pair.FacetValue == null)
            {
                missingCount++;
            }
            else
            {
                totalCount++;
                facetCounts.Merge(pair.FacetValue, 1, (a, b) => a + b);
            }
        }

        // Terms must be presented to addFacetCount in ascending byte order: GroupedFacetResult's
        // internal currentMin optimization assumes sorted input. TreeSet gives us that order.
        TreeSet<BytesRef> sortedTerms = new TreeSet<BytesRef>(facetCounts.KeySet());
        if (minCount == 0)
        {
            // Union in-range terms from all collectors so that zero-count terms are included.
            foreach (FacetCollector collector in collectors)
            {
                sortedTerms.AddAll(collector.allFacetTermsInRange);
            }
        }

        GroupedFacetResult result = new GroupedFacetResult(size, minCount, orderByCount, totalCount, missingCount);
        foreach (BytesRef term in sortedTerms)
        {
            result.AddFacetCount(term, facetCounts.GetOrDefault(term, 0));
        }

        return result;
    }

    /// <summary>
    /// Per-slice collector. During collection, (groupOrd, facetOrd) pairs are tracked as packed longs
    /// to avoid <see cref="BytesRef"/> allocations in the hot path. Ordinals are translated to term values
    /// once per segment at <c>finish()</c> time. Cross-slice deduplication is performed by <see cref="TermGroupFacetCollectorManager.Reduce"/>.
    /// </summary>
    public class FacetCollector : ICollector
    {
        private readonly string groupField;
        private readonly string facetField;
        private readonly bool facetFieldMultivalued;
        private readonly BytesRef facetPrefix;
        private readonly bool needAllFacetTerms;

        // Accumulated across all segments processed by this collector's slice.
        internal readonly HashSet<GroupFacetPair> groupFacetPairs = new HashSet<GroupFacetPair>();
        // Populated only when needAllFacetTerms=true (minCount==0), for zero-count term support.
        internal readonly HashSet<BytesRef> allFacetTermsInRange = new HashSet<BytesRef>();

        internal FacetCollector(string groupField, string facetField, bool facetFieldMultivalued, BytesRef facetPrefix, bool needAllFacetTerms)
        {
            this.groupField = groupField;
            this.facetField = facetField;
            this.facetFieldMultivalued = facetFieldMultivalued;
            this.facetPrefix = facetPrefix;
            this.needAllFacetTerms = needAllFacetTerms;
        }

        public virtual ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            return facetFieldMultivalued ? new MVLeafCollector(this, context) : new SVLeafCollector(this, context);
        }

        public virtual ScoreMode ScoreMode => ScoreMode.CompleteNoScores;

        // Packs (groupOrd, facetOrd) into a single long. Adding 1 to each maps the missing sentinel
        // (-1) to 0, making the encoding unambiguous for non-negative ordinal values.
        private static long EncodePair(int groupOrd, int facetOrd)
        {
            return (((long)groupOrd + 1) << 32) | ((long)facetOrd + 1);
        }

        // Single-valued facet field implementation.
        private class SVLeafCollector : ILeafCollector
        {
            private readonly FacetCollector pclass;
            private readonly SortedDocValues groupDV;
            private readonly SortedDocValues facetDV;
            private readonly int startFacetOrd; // -1 when no prefix, to allow missing facet value through
            private readonly int endFacetOrd;
            private readonly LongHashSet segmentPairs = new LongHashSet();

            internal SVLeafCollector(FacetCollector pclass, LeafReaderContext context)
            {
                this.pclass = pclass;
                groupDV = DocValues.GetSorted(context.Reader, pclass.groupField);
                facetDV = DocValues.GetSorted(context.Reader, pclass.facetField);
                int sf, ef;
                if (pclass.facetPrefix != null)
                {
                    sf = facetDV.LookupTerm(pclass.facetPrefix);
                    if (sf < 0)
                    {
                        sf = -sf - 1;
                    }

                    BytesRefBuilder end = new BytesRefBuilder();
                    end.Append(pclass.facetPrefix);
                    end.Append(UnicodeUtil.BigTerm);
                    ef = facetDV.LookupTerm(end.Get());
                    if (Asserts.Enabled && !(ef < 0))
                        throw new InvalidOperationException("ef<0");
                    ef = -ef - 1;
                }
                else
                {
                    sf = -1;
                    ef = facetDV.ValueCount;
                }

                startFacetOrd = sf;
                endFacetOrd = ef;
            }

            public virtual void SetScorer(Scorable scorer)
            {
            }

            public virtual void Collect(int doc)
            {
                if (doc > facetDV.DocID)
                {
                    facetDV.Advance(doc);
                }

                int facetOrd = doc == facetDV.DocID ? facetDV.OrdValue : -1;
                if (facetOrd < startFacetOrd || facetOrd >= endFacetOrd)
                {
                    return;
                }

                if (doc > groupDV.DocID)
                {
                    groupDV.Advance(doc);
                }

                int groupOrd = doc == groupDV.DocID ? groupDV.OrdValue : -1;
                segmentPairs.Add(EncodePair(groupOrd, facetOrd));
            }

            public virtual void Finish()
            {
                foreach (var cursor in segmentPairs)
                {
                    int groupOrd = (int)(cursor.value >>> 32) - 1;
                    int facetOrd = (int)(cursor.value & 0xFFFFFFFFL) - 1;
                    BytesRef groupValue = groupOrd < 0 ? null : BytesRef.DeepCopyOf(groupDV.LookupOrd(groupOrd));
                    BytesRef facetValue = facetOrd < 0 ? null : BytesRef.DeepCopyOf(facetDV.LookupOrd(facetOrd));
                    pclass.groupFacetPairs.Add(new GroupFacetPair(groupValue, facetValue));
                }

                segmentPairs.Clear();
                if (pclass.needAllFacetTerms)
                {
                    int start = startFacetOrd < 0 ? 0 : startFacetOrd;
                    if (start < endFacetOrd)
                    {
                        TermsEnum tenum = facetDV.GetTermsEnum();
                        tenum.SeekExact(start);
                        for (int i = start; i < endFacetOrd; i++)
                        {
                            BytesRef term = tenum.Term;
                            if (!pclass.allFacetTermsInRange.Contains(term))
                            {
                                pclass.allFacetTermsInRange.Add(BytesRef.DeepCopyOf(term));
                            }

                            if (i + 1 < endFacetOrd)
                            {
                                tenum.Next();
                            }
                        }
                    }
                }
            }
        }

        // Multi-valued facet field implementation.
        private class MVLeafCollector : ILeafCollector
        {
            private readonly FacetCollector pclass;
            private readonly SortedDocValues groupDV;
            private readonly SortedSetDocValues facetDV;
            private readonly int facetFieldNumTerms;
            private readonly int startFacetOrd;
            private readonly int endFacetOrd;
            private readonly LongHashSet segmentPairs = new LongHashSet();

            internal MVLeafCollector(FacetCollector pclass, LeafReaderContext context)
            {
                this.pclass = pclass;
                groupDV = DocValues.GetSorted(context.Reader, pclass.groupField);
                facetDV = DocValues.GetSortedSet(context.Reader, pclass.facetField);
                facetFieldNumTerms = (int)facetDV.ValueCount;
                int sf, ef;
                if (pclass.facetPrefix != null)
                {
                    if (facetFieldNumTerms == 0)
                    {
                        sf = 0;
                        ef = 0;
                    }
                    else
                    {
                        TermsEnum tenum = facetDV.GetTermsEnum();
                        TermsEnum.SeekStatus status = tenum.SeekCeil(pclass.facetPrefix);
                        if (status == TermsEnum.SeekStatus.End)
                        {
                            sf = 0;
                            ef = 0;
                        }
                        else
                        {
                            sf = (int)tenum.Ord;
                            BytesRefBuilder end = new BytesRefBuilder();
                            end.Append(pclass.facetPrefix);
                            end.Append(UnicodeUtil.BigTerm);
                            status = tenum.SeekCeil(end.Get());
                            ef = (status == TermsEnum.SeekStatus.End) ? facetFieldNumTerms : (int)tenum.Ord;
                        }
                    }
                }
                else
                {
                    sf = 0;
                    ef = facetFieldNumTerms;
                }

                startFacetOrd = sf;
                endFacetOrd = ef;
            }

            public virtual void SetScorer(Scorable scorer)
            {
            }

            public virtual void Collect(int doc)
            {
                if (doc > facetDV.DocID)
                {
                    facetDV.Advance(doc);
                }

                bool hasFacetDocValues = doc == facetDV.DocID;
                if (hasFacetDocValues)
                {
                    int groupOrd = int.MinValue; // lazily fetched on first in-range facet ord
                    for (int i = 0; i < facetDV.DocValueCount; i++)
                    {
                        int facetOrd = (int)facetDV.NextOrd();
                        if (facetOrd >= startFacetOrd && facetOrd < endFacetOrd)
                        {
                            if (groupOrd == int.MinValue)
                            {
                                if (doc > groupDV.DocID)
                                {
                                    groupDV.Advance(doc);
                                }

                                groupOrd = doc == groupDV.DocID ? groupDV.OrdValue : -1;
                            }

                            segmentPairs.Add(EncodePair(groupOrd, facetOrd));
                        }
                    }
                }
                else if (pclass.facetPrefix == null)
                {
                    // No facet values at all and no prefix: count as missing (facetOrd = -1).
                    if (doc > groupDV.DocID)
                    {
                        groupDV.Advance(doc);
                    }

                    int groupOrd = doc == groupDV.DocID ? groupDV.OrdValue : -1;
                    segmentPairs.Add(EncodePair(groupOrd, -1));
                }
            }

            public virtual void Finish()
            {
                foreach (var cursor in segmentPairs)
                {
                    int groupOrd = (int)(cursor.value >>> 32) - 1;
                    int facetOrd = (int)(cursor.value & 0xFFFFFFFFL) - 1;
                    BytesRef groupValue = groupOrd < 0 ? null : BytesRef.DeepCopyOf(groupDV.LookupOrd(groupOrd));
                    BytesRef facetValue = facetOrd < 0 ? null : BytesRef.DeepCopyOf(facetDV.LookupOrd((long)facetOrd));
                    pclass.groupFacetPairs.Add(new GroupFacetPair(groupValue, facetValue));
                }

                segmentPairs.Clear();
                if (pclass.needAllFacetTerms && startFacetOrd < endFacetOrd)
                {
                    TermsEnum tenum = facetDV.GetTermsEnum();
                    tenum.SeekExact(startFacetOrd);
                    for (int i = startFacetOrd; i < endFacetOrd; i++)
                    {
                        BytesRef term = tenum.Term;
                        if (!pclass.allFacetTermsInRange.Contains(term))
                        {
                            pclass.allFacetTermsInRange.Add(BytesRef.DeepCopyOf(term));
                        }

                        if (i + 1 < endFacetOrd)
                        {
                            tenum.Next();
                        }
                    }
                }
            }
        }

        internal record GroupFacetPair(BytesRef GroupValue, BytesRef FacetValue)
        {
        }
    }
}
