using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Index;

/// <summary>
/// Sorts documents of a given index by returning a permutation on the document IDs.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Sorter
{
    internal readonly Sort sort;
    /// <summary>
    /// Creates a new Sorter to sort the index with <c>sort</c>
    /// </summary>
    internal Sorter(Sort sort)
    {
        if (sort.NeedsScores())
        {
            throw new ArgumentException("Cannot sort an index with a Sort that refers to the relevance score");
        }

        this.sort = sort;
    }

    /// <summary>
    /// A permutation of doc IDs. For every document ID between <c>0</c> and <see cref="IndexReader.MaxDoc()"/>, <c>oldToNew(newToOld(docID))</c> must return <c>docID</c>.
    /// </summary>
    public abstract class DocMap
    {
        /// <summary>
        /// Sole constructor.
        /// </summary>
        protected DocMap()
        {
        }

        /// <summary>
        /// Given a doc ID from the original index, return its ordinal in the sorted index.
        /// </summary>
        public abstract int OldToNew(int docID);
        /// <summary>
        /// Given the ordinal of a doc ID, return its doc ID in the original index.
        /// </summary>
        public abstract int NewToOld(int docID);
        /// <summary>
        /// Return the number of documents in this map. This must be equal to the number of documents of the <c>lucene.index.LeafReader</c> which is sorted.
        /// </summary>
        public abstract int Size();
    }

    /// <summary>
    /// Check consistency of a <see cref="DocMap"/>, useful for assertions.
    /// </summary>
    internal static bool IsConsistent(DocMap docMap)
    {
        int maxDoc = docMap.Size();
        for (int i = 0; i < maxDoc; ++i)
        {
            int newID = docMap.OldToNew(i);
            int oldID = docMap.NewToOld(newID);
            if (Asserts.Enabled && !(newID >= 0 && newID < maxDoc))
                throw new InvalidOperationException("doc IDs must be in [0-" + maxDoc + "[, got " + newID);
            if (Asserts.Enabled && !(i == oldID))
                throw new InvalidOperationException("mapping is inconsistent: " + i + " --oldToNew--> " + newID + " --newToOld--> " + oldID);
            if (i != oldID || newID < 0 || newID >= maxDoc)
            {
                return false;
            }
        }

        return true;
    }

    private sealed class DocValueSorter : TimSorter
    {
        private readonly int[] docs;
        private readonly IIndexSorter.DocComparator comparator;
        private readonly int[] tmp;
        internal DocValueSorter(int[] docs, IIndexSorter.DocComparator comparator) : base(docs.Length / 64)
        {
            this.docs = docs;
            this.comparator = comparator;
            tmp = new int[docs.Length / 64];
        }

        protected override int Compare(int i, int j)
        {
            return comparator(docs[i], docs[j]);
        }

        protected override void Swap(int i, int j)
        {
            int tmpDoc = docs[i];
            docs[i] = docs[j];
            docs[j] = tmpDoc;
        }

        protected override void Copy(int src, int dest)
        {
            docs[dest] = docs[src];
        }

        protected override void Save(int i, int len)
        {
            Array.Copy(docs, i, tmp, 0, len);
        }

        protected override void Restore(int i, int j)
        {
            docs[j] = tmp[i];
        }

        protected override int CompareSaved(int i, int j)
        {
            return comparator(tmp[i], docs[j]);
        }
    }

    /// <summary>
    /// Computes the old-to-new permutation over the given comparator.
    /// </summary>
    private static PackableDocMap Sort(int maxDoc, IIndexSorter.DocComparator comparator)
    {
        // check if the index is sorted
        bool sorted = true;
        for (int i = 1; i < maxDoc; ++i)
        {
            if (comparator(i - 1, i) > 0)
            {
                sorted = false;
                break;
            }
        }

        if (sorted)
        {
            return null;
        }

        // sort doc IDs
        int[] docs = new int[maxDoc];
        for (int i = 0; i < maxDoc; i++)
        {
            docs[i] = i;
        }

        DocValueSorter sorter = new DocValueSorter(docs, comparator);
        // It can be common to sort a reader, add docs, sort it again, ... and in
        // that case timSort can save a lot of time
        // docs is now the newToOld mapping
        sorter.Sort(0, docs.Length);
        // The reason why we use MonotonicAppendingLongBuffer here is that it
        // wastes very little memory if the index is in random order but can save
        // a lot of memory if the index is already "almost" sorted
        PackedLongValues.Builder newToOldBuilder = PackedLongValues.MonotonicBuilder(PackedInts.COMPACT);
        for (int i = 0; i < maxDoc; ++i)
        {
            newToOldBuilder.Add(docs[i]);
        }

        PackedLongValues newToOld = newToOldBuilder.Build();
        // invert the docs mapping:
        for (int i = 0; i < maxDoc; ++i)
        {
            docs[(int)newToOld[i]] = i;
        }

        return new PackableDocMap(docs, newToOld, maxDoc);
    }

    /// <summary>
    /// <para>
    /// Returns a mapping from the old document ID to its new location in the sorted index.
    /// Implementations can use the auxiliary <see cref="Sort(int, IIndexSorter.DocComparator)"/> to compute
    /// the old-to-new permutation given a list of documents and their corresponding values.
    /// </para>
    /// <para>
    /// A return value of <c>null</c> is allowed and means that <c>reader</c> is already
    /// sorted.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> deleted documents are expected to appear in the mapping as well, they will
    /// however be marked as deleted in the sorted view.
    /// </para>
    /// </summary>
    internal DocMap Sort(LeafReader reader)
    {
        SortField[] fields = sort.GetSort();
        IIndexSorter.DocComparator[] comparators = new IIndexSorter.DocComparator[fields.Length];
        Func<IIndexSorter.DocComparator, IIndexSorter.DocComparator> comparatorWrapper = (@in) => @in;
        LeafMetaData metaData = reader.GetMetaData();
        FieldInfos fieldInfos = reader.GetFieldInfos();
        if (metaData.hasBlocks && fieldInfos.GetParentField() != null)
        {
            BitSet parents = BitSet.Of(reader.GetNumericDocValues(fieldInfos.GetParentField()), reader.MaxDoc());
            comparatorWrapper = (@in) => (docID1, docID2) => @in(parents.NextSetBit(docID1), parents.NextSetBit(docID2));
        }

        if (metaData.hasBlocks && fieldInfos.GetParentField() == null && metaData.createdVersionMajor >= Version.LUCENE_10_0_0.major)
        {
            throw new CorruptIndexException("parent field is not set but the index has blocks. indexCreatedVersionMajor: " + metaData.createdVersionMajor, "Sorter");
        }

        for (int i = 0; i < fields.Length; i++)
        {
            IIndexSorter sorter = fields[i].GetIndexSorter();
            if (sorter == null)
            {
                throw new ArgumentException("Cannot use sortfield + " + fields[i] + " to sort indexes");
            }

            comparators[i] = comparatorWrapper.Apply(sorter.GetDocComparator(reader, reader.MaxDoc()));
        }

        return Sort(reader.MaxDoc(), comparators);
    }

    internal DocMap Sort(int maxDoc, IIndexSorter.DocComparator[] comparators)
    {
        PackableDocMap packableDocMap = SortAndLeaveUnpacked(maxDoc, comparators);
        return packableDocMap != null ? packableDocMap.Pack() : packableDocMap;
    }

    internal PackableDocMap SortAndLeaveUnpacked(int maxDoc, IIndexSorter.DocComparator[] comparators)
    {
        IIndexSorter.DocComparator comparator = (docID1, docID2) =>
        {
            for (int i = 0; i < comparators.Length; i++)
            {
                int comp = comparators[i](docID1, docID2);
                if (comp != 0)
                {
                    return comp;
                }
            }

            // docid order tiebreak
            return docID1.CompareTo(docID2);
        };
        return Sort(maxDoc, comparator);
    }

    /// <summary>
    /// <para>
    /// Returns the identifier of this <c>Sorter</c>.
    /// </para>
    /// <para>
    /// This identifier is similar to <c>object.GetHashCode()</c> and should be chosen so that two
    /// instances of this class that sort documents likewise will have the same identifier. On the
    /// contrary, this identifier should be different on different <see cref="Lucene.Search.Sort">sorts</see>.
    /// </para>
    /// </summary>
    public string GetID()
    {
        return sort.ToString();
    }

    public override string ToString()
    {
        return GetID();
    }

    /// <summary>
    /// A <see cref="DocMap"/> that can keep oldToNew in either packed or unpacked form.
    /// </summary>
    internal sealed class PackableDocMap : DocMap
    {
        private readonly PackedLongValues newToOld;
        private readonly int maxDoc;
        private readonly int[] oldToNewUnpacked;
        private readonly PackedLongValues oldToNewPacked;
        internal PackableDocMap(int[] oldToNewUnpacked, PackedLongValues newToOld, int maxDoc)
        {
            this.oldToNewUnpacked = oldToNewUnpacked;
            this.oldToNewPacked = null;
            this.newToOld = newToOld;
            this.maxDoc = maxDoc;
        }

        internal PackableDocMap(PackedLongValues oldToNewPacked, PackedLongValues newToOld, int maxDoc)
        {
            this.oldToNewUnpacked = null;
            this.oldToNewPacked = oldToNewPacked;
            this.newToOld = newToOld;
            this.maxDoc = maxDoc;
        }

        public override int OldToNew(int docID)
        {
            if (oldToNewUnpacked != null)
            {
                return oldToNewUnpacked[docID];
            }
            else
            {
                return (int)oldToNewPacked[docID];
            }
        }

        public override int NewToOld(int docID)
        {
            return (int)newToOld[docID];
        }

        /// <summary>
        /// Pack the internal representations into more compact forms. No-op if already packed.
        /// </summary>
        internal DocMap Pack()
        {
            if (oldToNewPacked != null)
            {
                return this;
            }

            PackedLongValues.Builder oldToNewBuilder = PackedLongValues.MonotonicBuilder(PackedInts.COMPACT);
            for (int i = 0; i < maxDoc; ++i)
            {
                oldToNewBuilder.Add(oldToNewUnpacked[i]);
            }

            return new PackableDocMap(oldToNewBuilder.Build(), newToOld, maxDoc);
        }

        public override int Size()
        {
            return maxDoc;
        }
    }
}
