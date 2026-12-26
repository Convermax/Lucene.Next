using Lucene.Util;

namespace Lucene.Facet;

/// <summary>
/// Keeps highest results, first by largest value, then tie-break by smallest ord.
/// </summary>
public abstract class TopOrdAndNumberQueue : PriorityQueue<TopOrdAndNumberQueue.OrdAndValue>
{
    /// <summary>
    /// Holds a single entry.
    /// </summary>
    public abstract class OrdAndValue
    {
        /// <summary>
        /// Ordinal of the entry.
        /// </summary>
        public int Ord;

        /// <summary>
        /// Default constructor.
        /// </summary>
        public OrdAndValue()
        {
        }

        /// <summary>
        /// Compare with another <see cref="OrdAndValue"/>.
        /// </summary>
        public abstract bool LessThan(OrdAndValue other);

        /// <summary>
        /// Get the value stored in this <see cref="OrdAndValue"/>.
        /// </summary>
        public abstract Number GetValue();
    }

    /// <summary>
    /// Sole constructor.
    /// </summary>
    public TopOrdAndNumberQueue(int topN) : base(topN, (a, b) => a.LessThan(b))
    {
    }

    /// <summary>
    /// Create a new <see cref="Lucene.Facet.TopOrdAndNumberQueue.OrdAndValue"/> of the
    /// appropriate type.
    /// </summary>
    public abstract OrdAndValue NewOrdAndValue();
}
