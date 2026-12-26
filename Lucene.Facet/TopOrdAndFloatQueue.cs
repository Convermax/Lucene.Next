namespace Lucene.Facet;

/// <summary>
/// Keeps highest results, first by largest float value, then tie-break by smallest ord.
/// </summary>
public class TopOrdAndFloatQueue : TopOrdAndNumberQueue
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public TopOrdAndFloatQueue(int topN) : base(topN)
    {
    }

    /// <summary>
    /// Holds an ordinal and a float value.
    /// </summary>
    public sealed class OrdAndFloat : OrdAndValue
    {
        /// <summary>
        /// The value corresponding to the ordinal is a float.
        /// </summary>
        public float Value;

        /// <summary>
        /// Default constructor.
        /// </summary>
        public OrdAndFloat()
        {
        }

        public override bool LessThan(OrdAndValue other)
        {
            OrdAndFloat otherOrdAndFloat = (OrdAndFloat)other;
            if (Value < otherOrdAndFloat.Value)
            {
                return true;
            }

            if (Value > otherOrdAndFloat.Value)
            {
                return false;
            }

            return Ord > otherOrdAndFloat.Ord;
        }

        public override Number GetValue() => Value;
    }

    public override OrdAndValue NewOrdAndValue()
    {
        return new OrdAndFloat();
    }
}
