using Lucene.Store;

namespace Lucene.Index;

public record StoredFieldDataInput(Lucene.Store.DataInput @in, int length)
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
    public virtual Lucene.Store.DataInput GetDataInput()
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
