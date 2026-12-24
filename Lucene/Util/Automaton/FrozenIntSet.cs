using J2N;

namespace Lucene.Util.Automaton;

internal sealed class FrozenIntSet : IntSet
{
    internal readonly int[] values;
    internal readonly int state;
    internal readonly long hashCode;
    internal FrozenIntSet(int[] values, long hashCode, int state)
    {
        this.values = values;
        this.state = state;
        this.hashCode = hashCode;
    }

    internal override int[] GetArray()
    {
        return values;
    }

    internal override int Size()
    {
        return values.Length;
    }

    internal override long LongHashCode()
    {
        return hashCode;
    }

    public override string ToString()
    {
        return DummyArrays.ToString(values);
    }
}
