using J2N;
using Lucene.Index;

namespace Lucene.Queries.Function.Valuesource;

/// <summary>
/// Function that returns a constant float16 vector value for every document.
/// </summary>
public class ConstKnnFloat16ValueSource : ValueSource
{
    private readonly short[] vector;

    public ConstKnnFloat16ValueSource(short[] constVector)
    {
        this.vector = Objects.RequireNonNull(constVector, "constVector");
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return new AnonymousFunctionValues(this);
    }

    private sealed class AnonymousFunctionValues(ConstKnnFloat16ValueSource pclass) : FunctionValues
    {
        public override short[] Float16VectorVal(int doc)
        {
            return pclass.vector;
        }

        public override string StrVal(int doc)
        {
            return DummyArrays.ToString(pclass.vector);
        }

        public override string ToString(int doc)
        {
            return pclass.Description() + '=' + StrVal(doc);
        }
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        ConstKnnFloat16ValueSource other = (ConstKnnFloat16ValueSource)o;
        return DummyArrays.Equals(vector, other.vector);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(GetType().GetHashCode(), DummyArrays.GetHashCode(vector));
    }

    public override string Description()
    {
        return "ConstKnnFloat16ValueSource(" + DummyArrays.ToString(vector) + ')';
    }
}
