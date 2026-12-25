namespace Lucene.Util.Bkd;

/// <summary>
/// Represents a dimensional point value written in the BKD tree.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IPointValue
{
    /// <summary>
    /// Returns the packed values for the dimensions
    /// </summary>
    BytesRef PackedValue { get; }
    /// <summary>
    /// Returns the docID
    /// </summary>
    int DocID { get; }
    /// <summary>
    /// Returns the byte representation of the packed value together with the docID
    /// </summary>
    BytesRef PackedValueDocIDBytes { get; }
}
