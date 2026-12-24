using Lucene.Util;

namespace Lucene.Documents;

public abstract class BinaryRangeDocValuesField : BinaryDocValuesField
{
    internal readonly string field;
    internal readonly byte[] packedValue;
    internal readonly int numDims;
    internal readonly int numBytesPerDimension;
    internal BinaryRangeDocValuesField(string field, byte[] packedValue, int numDims, int numBytesPerDimension) : base(field, new BytesRef(packedValue))
    {
        this.field = field;
        this.packedValue = packedValue;
        this.numDims = numDims;
        this.numBytesPerDimension = numBytesPerDimension;
    }
}
