using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy.Directories;

/// <summary>
/// A <see cref="ParallelTaxonomyArrays"/> that are initialized from the taxonomy index.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal class TaxonomyIndexArrays : ParallelTaxonomyArrays, IAccountable
{
    private static readonly int ChunkSizeBits = 13;
    internal static readonly int ChunkSize = 1 << ChunkSizeBits;
    private static readonly int ChunkMask = ChunkSize - 1;

    private readonly ChunkedIntArray parents;

    // the following two arrays are lazily initialized. note that we only keep a
    // single boolean member as volatile, instead of declaring the arrays
    // volatile. the code guarantees that only after the boolean is set to true,
    // the arrays are returned.
    private volatile bool initializedChildren = false;
    private ChunkedIntArray children, siblings;

    internal class ChunkedIntArray : ParallelTaxonomyArrays.IntArray
    {
        internal readonly int[][] values;

        internal ChunkedIntArray(int[][] values)
        {
            this.values = values;
        }

        public override int Get(int i)
        {
            return values[i >> ChunkSizeBits][i & ChunkMask];
        }

        public virtual void Set(int i, int val)
        {
            values[i >> ChunkSizeBits][i & ChunkMask] = val;
        }

        public override int Length()
        {
            return ((values.Length - 1) << ChunkSizeBits) + values[values.Length - 1].Length;
        }
    }

    /// <summary>
    /// Used by <see cref="Add(int, int)"/> after the array grew. Also, used for testing.
    /// </summary>
    internal TaxonomyIndexArrays(int[][] parents)
    {
        this.parents = new ChunkedIntArray(parents);
    }

    public TaxonomyIndexArrays(IndexReader reader)
    {
        int[][] parentArray = AllocateChunkedArray(reader.MaxDoc, 0);
        if (Asserts.Enabled && !(parentArray.Length > 0))
            throw new InvalidOperationException("parentArray.Length>0");
        if (parentArray[0].Length > 0)
        {
            InitParents(parentArray, reader, 0);
            parentArray[0][0] = TaxonomyReader.InvalidOrdinal;
        }

        parents = new ChunkedIntArray(parentArray);
    }

    public TaxonomyIndexArrays(IndexReader reader, TaxonomyIndexArrays copyFrom)
    {
        if (Asserts.Enabled && !(copyFrom != null))
            throw new InvalidOperationException("copyFrom!=null");

        // note that copyParents.length may be equal to reader.maxDoc(). this is not a bug
        // it may be caused if e.g. the taxonomy segments were merged, and so an updated
        // NRT reader was obtained, even though nothing was changed. this is not very likely
        // to happen.
        int[][] parentArray = AllocateChunkedArray(reader.MaxDoc, copyFrom.parents.values.Length - 1);
        if (Asserts.Enabled && !(parentArray.Length > 0))
            throw new InvalidOperationException("parentArray.Length>0");

        CopyChunkedArray(copyFrom.parents.values, parentArray);
        InitParents(parentArray, reader, copyFrom.parents.Length());
        parents = new ChunkedIntArray(parentArray);
        if (copyFrom.initializedChildren)
        {
            InitChildrenSiblings(copyFrom);
        }
    }

    private static int[][] AllocateChunkedArray(int size, int startFrom)
    {
        int chunkCount = (size >> ChunkSizeBits) + 1;
        int[][] array = new int[chunkCount][];
        for (int i = startFrom; i < chunkCount - 1; i++)
        {
            array[i] = new int[ChunkSize];
        }

        array[chunkCount - 1] = new int[size & ChunkMask];
        return array;
    }

    private static void CopyChunkedArray(int[][] oldArray, int[][] newArray)
    {
        // Copy all but the last (maybe partial) chunk from the old array
        if (oldArray.Length > 1)
        {
            Array.Copy(oldArray, 0, newArray, 0, oldArray.Length - 1);
        }

        int[] lastCopyChunk = oldArray[oldArray.Length - 1];
        Array.Copy(lastCopyChunk, 0, newArray[oldArray.Length - 1], 0, lastCopyChunk.Length);
    }

    private void InitChildrenSiblings(TaxonomyIndexArrays copyFrom)
    {
        lock (this)
        {
            if (!initializedChildren)
            { // must do this check !
                int startFrom;
                if (copyFrom == null)
                {
                    startFrom = 0;
                }
                else
                {
                    startFrom = copyFrom.parents.values.Length - 1;
                }

                int[][] childrenArray = AllocateChunkedArray(parents.Length(), startFrom);
                int[][] siblingsArray = AllocateChunkedArray(parents.Length(), startFrom);
                // Rely on these arrays being copied by reference, since we may modify them below
                children = new ChunkedIntArray(childrenArray);
                siblings = new ChunkedIntArray(siblingsArray);
                if (copyFrom != null)
                {
                    // called from the ctor, after we know copyFrom has initialized children/siblings
                    CopyChunkedArray(copyFrom.children.values, childrenArray);
                    CopyChunkedArray(copyFrom.siblings.values, siblingsArray);
                    ComputeChildrenSiblings(copyFrom.parents.Length());
                }
                else
                {
                    ComputeChildrenSiblings(0);
                }

                initializedChildren = true;
            }
        }
    }

    private void ComputeChildrenSiblings(int first)
    {
        // reset the youngest child of all ordinals. while this should be done only
        // for the leaves, we don't know up front which are the leaves, so we reset
        // all of them.
        int length = parents.Length();
        for (int i = first; i < length; i++)
        {
            children.Set(i, TaxonomyReader.InvalidOrdinal);
        }

        // the root category has no parent, and therefore no siblings
        if (first == 0)
        {
            first = 1;
            siblings.Set(0, TaxonomyReader.InvalidOrdinal);
        }

        int firstChunkStart = first - (first & ChunkMask);
        IntHashSet reallocatedChildChunks = new IntHashSet();
        for (int i = first; i < length; i++)
        {
            int parent = parents.Get(i);
            // The existing youngest child of the parent is the next older sibling of i.
            // note that parents[i] is always < i, so the right-hand-side of
            // the following line is already set when we get here
            siblings.Set(i, children.Get(parent));
            // The new youngest child of the parent is i.
            if (parent < firstChunkStart)
            {
                int chunkIdx = parent >> ChunkSizeBits;
                if (reallocatedChildChunks.Contains(chunkIdx) == false)
                {
                    reallocatedChildChunks.Add(chunkIdx);
                    int[] oldChildren = children.values[chunkIdx];
                    children.values[chunkIdx] = new int[ChunkSize];
                    Array.Copy(oldChildren, 0, children.values[chunkIdx], 0, oldChildren.Length);
                }
            }

            children.Set(parent, i);
        }
    }

    // Read the parents of the new categories
    private static void InitParents(int[][] parentsArray, IndexReader reader, int first)
    {
        if (reader.MaxDoc == first)
        {
            return;
        }

        foreach (LeafReaderContext leafContext in reader.Leaves)
        {
            int leafDocNum = leafContext.Reader.MaxDoc;
            if (leafContext.DocBase + leafDocNum <= first)
            {
                // skip this leaf if it does not contain new categories
                continue;
            }

            NumericDocValues parentValues = leafContext.Reader.GetNumericDocValues(Consts.FieldParentOrdinalNdv);
            if (parentValues == null)
            {
                throw new CorruptIndexException("Parent data field " + Consts.FieldParentOrdinalNdv + " does not exist", leafContext.Reader.ToString());
            }

            for (int doc = Math.Max(first - leafContext.DocBase, 0); doc < leafDocNum; doc++)
            {
                if (parentValues.AdvanceExact(doc) == false)
                {
                    throw new CorruptIndexException("Missing parent data for category " + (doc + leafContext.DocBase), reader.ToString());
                }

                int pos = doc + leafContext.DocBase;
                parentsArray[pos >> ChunkSizeBits][pos & ChunkMask] = MathUtils.ToIntExact(parentValues.LongValue);
            }
        }
    }

    /// <summary>
    /// <para>
    /// Adds the given ordinal/parent info and returns either a new instance if the underlying array
    /// had to grow, or this instance otherwise.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> you should call this method from a thread-safe code.
    /// </para>
    /// </summary>
    internal virtual TaxonomyIndexArrays Add(int ordinal, int parentOrdinal)
    {
        if (ordinal >= parents.Length())
        {
            int[][] newParents = AllocateChunkedArray(ArrayUtil.Oversize(ordinal + 1, sizeof(int)), parents.values.Length - 1);
            CopyChunkedArray(parents.values, newParents);
            newParents[ordinal >> ChunkSizeBits][ordinal & ChunkMask] = parentOrdinal;
            return new TaxonomyIndexArrays(newParents);
        }

        parents.Set(ordinal, parentOrdinal);
        return this;
    }

    /// <summary>
    /// Returns the parents array, where <c>parents[i]</c> denotes the parent of category ordinal
    /// <c>i</c>.
    /// </summary>
    public override ChunkedIntArray Parents()
    {
        return parents;
    }

    /// <summary>
    /// Returns the children array, where <c>children[i]</c> denotes the youngest child of category
    /// ordinal <c>i</c>. The youngest child is defined as the category that was added last to the
    /// taxonomy as an immediate child of <c>i</c>.
    /// </summary>
    public override ChunkedIntArray Children()
    {
        if (!initializedChildren)
        {
            InitChildrenSiblings(null);
        }

        // the array is guaranteed to be populated
        return children;
    }

    /// <summary>
    /// Returns the siblings array, where <c>siblings[i]</c> denotes the sibling of category ordinal
    /// <c>i</c>. The sibling is defined as the previous youngest child of <c>parents[i]</c>.
    /// </summary>
    public override ChunkedIntArray Siblings()
    {
        if (!initializedChildren)
        {
            InitChildrenSiblings(null);
        }

        // the array is guaranteed to be populated
        return siblings;
    }

    public virtual long RamBytesUsed
    {
        get
        {
            lock (this)
            {
                long ramBytesUsed = RamUsageEstimator.NumBytesObjectHeader + 3L * RamUsageEstimator.NumBytesObjectRef + 1;
                ramBytesUsed += RamUsageEstimator.ShallowSizeOf(parents);
                if (children != null)
                {
                    ramBytesUsed += RamUsageEstimator.ShallowSizeOf(children);
                }

                if (siblings != null)
                {
                    ramBytesUsed += RamUsageEstimator.ShallowSizeOf(siblings);
                }

                return ramBytesUsed;
            }
        }
    }

    public virtual ICollection<IAccountable> GetChildResources()
    {
        lock (this)
        {
            IList<IAccountable> resources = new List<IAccountable>();
            resources.Add(Accountables.NamedAccountable("parents", RamUsageEstimator.ShallowSizeOf(parents)));
            if (children != null)
            {
                resources.Add(Accountables.NamedAccountable("children", RamUsageEstimator.ShallowSizeOf(children)));
            }

            if (siblings != null)
            {
                resources.Add(Accountables.NamedAccountable("siblings", RamUsageEstimator.ShallowSizeOf(siblings)));
            }

            return Collections.UnmodifiableList(resources);
        }
    }
}
