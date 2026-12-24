using Lucene.Store;

namespace Lucene.Index;

/// <summary>
/// A fixed size DataInput which includes the length of the input. For use as a StoredField.
/// </summary>
/// <param name="in">the data input</param>
/// <param name="length">the length of the data input</param>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public record StoredFieldDataInput(DataInput @in, int length)
{
    /// <summary>
    /// Creates a StoredFieldDataInput from a ByteArrayDataInput
    /// </summary>
    public StoredFieldDataInput(ByteArrayDataInput byteArrayDataInput) : this(byteArrayDataInput, byteArrayDataInput.Length())
    {
    }

    /// <summary>
    /// Returns the data input
    /// </summary>
    public virtual DataInput GetDataInput()
    {
        return @in;
    }

    /// <summary>
    /// Returns the length of the data input
    /// </summary>
    public virtual int GetLength()
    {
        return length;
    }
}
