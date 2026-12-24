using J2N;
using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Util.Hnsw;

internal class MockVectorValues : FloatVectorValues
{
    private readonly int dimension;
    private readonly float[][] denseValues;
    internal readonly float[][] values;
    private readonly int numVectors;
    private readonly float[] scratch;
    internal static MockVectorValues FromValues(float[][] values)
    {
        float[] firstNonNull = null;
        int j = 0;
        while (firstNonNull == null && j < values.Length)
        {
            firstNonNull = values[j++];
        }

        int dimension = firstNonNull.Length;
        int maxDoc = values.Length;
        float[][] denseValues = new float[maxDoc][];
        int count = 0;
        for (int i = 0; i < maxDoc; i++)
        {
            if (values[i] != null)
            {
                denseValues[count++] = values[i];
            }
        }

        return new MockVectorValues(values, dimension, denseValues, count);
    }

    internal MockVectorValues(float[][] values, int dimension, float[][] denseValues, int numVectors)
    {
        this.dimension = dimension;
        this.values = values;
        this.denseValues = denseValues;
        this.numVectors = numVectors;
        this.scratch = new float[dimension];
    }

    public override int Size()
    {
        return values.Length;
    }

    public override int Dimension()
    {
        return dimension;
    }

    public override MockVectorValues Copy()
    {
        return new MockVectorValues(ArrayUtil.CopyArray(values), dimension, ArrayUtil.CopyArray(denseValues), numVectors);
    }

    public override float[] VectorValue(int ord)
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
