using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// A view of <see cref="FloatVectorValues"/> that returns every vector normalized to unit length.
/// </summary>
internal sealed class NormalizedFloatVectorValues : FloatVectorValues
{
    private readonly FloatVectorValues values;
    private readonly float[] normalizedVector;

    internal NormalizedFloatVectorValues(FloatVectorValues values)
    {
        this.values = values;
        this.normalizedVector = new float[values.Dimension()];
    }

    public override int Dimension()
    {
        return values.Dimension();
    }

    public override int Size()
    {
        return values.Size();
    }

    public override int OrdToDoc(int ord)
    {
        return values.OrdToDoc(ord);
    }

    public override float[] VectorValue(int ord)
    {
        Array.Copy(values.VectorValue(ord), 0, normalizedVector, 0, normalizedVector.Length);
        VectorUtil.L2normalize(normalizedVector);
        return normalizedVector;
    }

    public override bool Prefetch(int ord, int count)
    {
        return values.Prefetch(ord, count);
    }

    public override DocIndexIterator GetEnumerator()
    {
        return values.GetEnumerator();
    }

    public override NormalizedFloatVectorValues Copy()
    {
        return new NormalizedFloatVectorValues(values.Copy());
    }
}
