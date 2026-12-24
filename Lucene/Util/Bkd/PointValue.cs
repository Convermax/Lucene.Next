namespace Lucene.Util.Bkd;

public interface PointValue
{
    /// <summary>
    /// Returns the packed values for the dimensions
    /// </summary>
    BytesRef PackedValue();
    /// <summary>
    /// Returns the docID
    /// </summary>
    int DocID();
    /// <summary>
    /// Returns the byte representation of the packed value together with the docID
    /// </summary>
    BytesRef PackedValueDocIDBytes();
}
