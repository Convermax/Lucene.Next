using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Util.Hnsw;

internal class MockByteVectorValues : ByteVectorValues
{
    private readonly int dimension;
    private readonly byte[][] denseValues;
    internal readonly byte[][] values;
    private readonly int numVectors;
    private readonly BytesRef binaryValue;
    private readonly byte[] scratch;
    internal static MockByteVectorValues FromValues(byte[][] values)
    {
        byte[] firstNonNull = null;
        int j = 0;
        while (firstNonNull == null && j < values.Length)
        {
            firstNonNull = values[j++];
        }

        int dimension = firstNonNull.Length;
        int maxDoc = values.Length;
        byte[][] denseValues = new byte[maxDoc][];
        int count = 0;
        for (int i = 0; i < maxDoc; i++)
        {
            if (values[i] != null)
            {
                denseValues[count++] = values[i];
            }
        }

        return new MockByteVectorValues(values, dimension, denseValues, count);
    }

    internal MockByteVectorValues(byte[][] values, int dimension, byte[][] denseValues, int numVectors)
    {
        this.dimension = dimension;
        this.values = values;
        this.denseValues = denseValues;
        this.numVectors = numVectors;
        // used by tests that build a graph from bytes rather than floats
        binaryValue = new BytesRef(dimension);
        binaryValue.Length = dimension;
        scratch = new byte[dimension];
    }

    public override int Count => values.Length;

    public override int Dimension => dimension;

    public override MockByteVectorValues Copy()
    {
        return new MockByteVectorValues(ArrayUtil.CopyArray(values), dimension, ArrayUtil.CopyArray(denseValues), numVectors);
    }

    public override byte[] GetVectorValue(int ord)
    {
        if (LuceneTestCase.Random().NextBoolean())
        {
            return values[ord];
        }
        else
        {
            // Sometimes use the same scratch array repeatedly, mimicking what the codec will do.
            // This should help us catch cases of aliasing where the same ByteVectorValues source is used
            // twice in a
            // single computation.
            Array.Copy(values[ord], 0, scratch, 0, dimension);
            return scratch;
        }
    }

    public override DocIndexIterator GetIterator()
    {
        return CreateDenseIterator();
    }
}
