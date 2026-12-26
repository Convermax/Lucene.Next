namespace Lucene.Facet;

/// <summary>
/// Keeps highest results, first by largest int value, then tie-break by smallest ord.
/// </summary>
public class TopOrdAndIntQueue : TopOrdAndNumberQueue
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public TopOrdAndIntQueue(int topN) : base(topN)
    {
    }

    /// <summary>
    /// Holds an ordinal and an int value.
    /// </summary>
    public sealed class OrdAndInt : OrdAndValue
    {
        /// <summary>
        /// The value corresponding to the ordinal is an int.
        /// </summary>
        public int Value;

        /// <summary>
        /// Default constructor.
        /// </summary>
        public OrdAndInt()
        {
        }

        public override bool LessThan(OrdAndValue other)
        {
            OrdAndInt otherOrdAndInt = (OrdAndInt)other;
            if (Value < otherOrdAndInt.Value)
            {
                return true;
            }

            if (Value > otherOrdAndInt.Value)
            {
                return false;
            }

            return Ord > otherOrdAndInt.Ord;
        }

        public override Number GetValue() => Value;
    }

    public override OrdAndValue NewOrdAndValue()
    {
        return new OrdAndInt();
    }
}
