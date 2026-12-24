using Lucene.Util;

namespace Lucene.Index;

public abstract class BinaryDocValues : DocValuesIterator
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected BinaryDocValues()
    {
    }

    /// <summary>
    /// Returns the binary value for the current document ID. It is illegal to call this method after
    /// {@link #advanceExact(int)} returned {@code false}.
    /// </summary>
    /// <returns>binary value</returns>
    public abstract BytesRef BinaryValue();
}
