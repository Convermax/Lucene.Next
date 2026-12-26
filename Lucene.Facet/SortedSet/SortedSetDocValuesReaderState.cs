using Lucene.Index;
using Lucene.Util;

namespace Lucene.Facet.SortedSet;

/// <summary>
/// <para>
/// Wraps a <see cref="IndexReader"/> and resolves ords using existing <see cref="SortedSetDocValues"/> APIs
/// without a separate taxonomy index. This makes faceting a bit slower, adds some cost at reopen
/// time, but avoids managing the separate taxonomy index. In addition, the tie-break during faceting
/// is now meaningful (in label sorted order).
/// </para>
/// <para>
/// <b>NOTE</b>: creating an instance of this class is somewhat costly, as it computes per-segment
/// ordinal maps, so you should create it once and re-use that one instance for a given <see cref="IndexReader"/>.
/// </para>
/// </summary>
public abstract class SortedSetDocValuesReaderState : IAccountable
{
    /// <summary>
    /// Holds start/end range of ords, which maps to one dimension. Only used for flat hierarchies.
    /// </summary>
    /// <param name="Start">Start of range, inclusive:</param>
    /// <param name="End">End of range, inclusive:</param>
    public record OrdRange(int Start, int End)
    {
        /// <summary>
        /// Iterates from start to end ord (inclusive)
        /// </summary>
        public virtual PrimitiveIterator.OfInt GetEnumerator()
        {
            return new AnonymousOfInt(Start, End);
        }

        private sealed class AnonymousOfInt(int start, int end) : PrimitiveIterator.OfInt
        {
            internal int current = start;

            public override int NextInt()
            {
                if (current > end)
                {
                    return InvalidOrdinal;
                }

                return current++;
            }

            public override bool HasNext()
            {
                return current <= end;
            }
        }
    }

    /// <summary>
    /// Holds children and sibling information for a single dimension. Only used with hierarchical
    /// dimensions.
    /// </summary>
    public sealed class DimTree
    {
        private readonly FixedBitSet hasChildren;
        // TODO: This array can take up a lot of space. Change type based on input size maybe?
        private readonly int[] siblings;

        /// <summary>
        /// The first ord of the dimension
        /// </summary>
        public readonly int DimStartOrd;

        /// <summary>
        /// Sibling and children must be of same length
        /// </summary>
        public DimTree(int dimStartOrd, IList<int> sibling, IList<bool> hasChildren)
        {
            if (sibling.Count != hasChildren.Count)
            {
                throw new ArgumentException("Sibling list and children list must have the same size. Got sibling list size of " + sibling.Count + " and child list size of " + hasChildren.Count);
            }

            this.hasChildren = new FixedBitSet(hasChildren.Count);
            this.siblings = new int[sibling.Count];
            for (int i = 0; i < sibling.Count; i++)
            {
                if (hasChildren[i])
                {
                    if (Asserts.Enabled && !(i < sibling.Count - 1))
                        throw new InvalidOperationException("i<sibling.Count-1");
                    this.hasChildren.Set(i);
                }

                if (Asserts.Enabled && !(this.siblings[i] < sibling.Count))
                    throw new InvalidOperationException("this.siblings[i]<sibling.Count");
                this.siblings[i] = sibling[i];
            }

            this.DimStartOrd = dimStartOrd;
        }

        /// <summary>
        /// Iterates through all first level children of dimension
        /// </summary>
        public PrimitiveIterator.OfInt GetEnumerator()
        {
            return GetEnumerator(DimStartOrd);
        }

        /// <summary>
        /// Iterates through all children of given pathOrd
        /// </summary>
        public PrimitiveIterator.OfInt GetEnumerator(int pathOrd)
        {
            return new AnonymousOfInt1(this, pathOrd);
        }

        private sealed class AnonymousOfInt1(DimTree pclass, int pathOrd) : PrimitiveIterator.OfInt
        {
            internal bool atStart = true;
            internal int currentOrd = pathOrd - pclass.DimStartOrd;

            public override int NextInt()
            {
                if (atStart)
                {
                    if (currentOrd < 0 || currentOrd >= pclass.hasChildren.Length)
                    {
                        return InvalidOrdinal;
                    }

                    atStart = false;
                    if (pclass.hasChildren.Get(currentOrd))
                    {
                        currentOrd++;
                        return currentOrd + pclass.DimStartOrd;
                    }
                    else
                    {
                        return InvalidOrdinal;
                    }
                }
                else
                {
                    currentOrd = pclass.siblings[currentOrd];
                    return currentOrd + pclass.DimStartOrd;
                }
            }

            public override bool HasNext()
            {
                if (atStart)
                {
                    if (currentOrd < 0 || currentOrd >= pclass.hasChildren.Length)
                    {
                        return false;
                    }

                    return pclass.hasChildren.Get(currentOrd);
                }
                else
                {
                    return pclass.siblings[currentOrd] != InvalidOrdinal;
                }
            }
        }
    }

    /// <summary>
    /// Invalid ordinal const
    /// </summary>
    public static readonly int InvalidOrdinal = -1;

    /// <summary>
    /// Sole constructor.
    /// </summary>
    protected SortedSetDocValuesReaderState()
    {
    }

    /// <summary>
    /// Return top-level doc values.
    /// </summary>
    public abstract SortedSetDocValues GetDocValues();

    /// <summary>
    /// Indexed field we are reading.
    /// </summary>
    public abstract string Field { get; }

    /// <summary>
    /// Returns top-level index reader.
    /// </summary>
    public abstract IndexReader Reader { get; }

    /// <summary>
    /// Number of unique labels.
    /// </summary>
    public abstract int Size { get; }

    /// <summary>
    /// Returns the associated facet config.
    /// </summary>
    public abstract FacetsConfig FacetsConfig { get; }

    /* Only used for flat facets (dim/value) */

    /// <summary>
    /// Returns the <see cref="OrdRange"/> for this dimension.
    /// </summary>
    public abstract OrdRange GetOrdRange(string dim);

    /// <summary>
    /// Returns mapping from prefix to <see cref="OrdRange"/>.
    /// </summary>
    public abstract Dictionary<string, OrdRange> PrefixToOrdRange { get; }

    /* Only used for hierarchical facets */

    /// <summary>
    /// Returns mapping from prefix to <see cref="DimTree"/>
    /// </summary>
    public abstract DimTree GetDimTree(string dim);

    /// <summary>
    /// Returns a list of all dimensions
    /// </summary>
    public abstract IEnumerable<string> Dims { get; }

    public abstract long RamBytesUsed { get; }

    public virtual ICollection<IAccountable> GetChildResources() => Collections.EmptyList<IAccountable>();
}
