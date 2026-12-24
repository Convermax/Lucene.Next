using J2N;
using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Util.Hnsw;

internal class MockFloat16VectorValues : Float16VectorValues
{
    private readonly int dimension;
    private readonly short[][] denseValues;
    internal readonly short[][] values;
    private readonly int numVectors;
    private readonly short[] scratch;

    internal static MockFloat16VectorValues FromValues(short[][] values)
    {
        short[] firstNonNull = null;
        int j = 0;
        while (firstNonNull == null && j < values.Length)
        {
            firstNonNull = values[j++];
        }

        int dimension = firstNonNull.Length;
        int maxDoc = values.Length;
        short[][] denseValues = new short[maxDoc][];
        int count = 0;
        for (int i = 0; i < maxDoc; i++)
        {
            if (values[i] != null)
            {
                denseValues[count++] = values[i];
            }
        }

        return new MockFloat16VectorValues(values, dimension, denseValues, count);
    }

    internal MockFloat16VectorValues(short[][] values, int dimension, short[][] denseValues, int numVectors)
    {
        this.dimension = dimension;
        this.values = values;
        this.denseValues = denseValues;
        this.numVectors = numVectors;
        this.scratch = new short[dimension];
    }

    public override int Size()
    {
        return values.Length;
    }

    public override int Dimension()
    {
        return dimension;
    }

    public override MockFloat16VectorValues Copy()
    {
        return new MockFloat16VectorValues(ArrayUtil.CopyArray(values), dimension, ArrayUtil.CopyArray(denseValues), numVectors);
    }

    public override short[] VectorValue(int ord)
    {
        if (LuceneTestCase.Random().NextBoolean())
        {
            return values[ord];
        }
        else
        {
            // Sometimes use the same scratch array repeatedly, mimicking what the codec will do.
            // This should help us catch cases of aliasing where the same vector values source is used
            // twice in a single computation.
            Array.Copy(values[ord], 0, scratch, 0, dimension);
            return scratch;
        }
    }

    public override DocIndexIterator GetEnumerator()
    {
        return CreateDenseIterator();
    }
}
