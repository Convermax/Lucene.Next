using Lucene.Index;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Function that returns a constant byte vector value for every document.
/// </summary>
public class ConstKnnByteVectorValueSource : ValueSource
{
    private readonly byte[] vector;
    public ConstKnnByteVectorValueSource(byte[] constVector)
    {
        this.vector = Objects.RequireNonNull(constVector, "constVector");
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return new AnonymousFunctionValues(this);
    }

    private sealed class AnonymousFunctionValues : FunctionValues
    {
        public override byte[] ByteVectorVal(int doc)
        {
            return this.pclass.vector;
        }

        public override string StrVal(int doc)
        {
            return Arrays.ToString(this.pclass.vector);
        }

        public override string ToString(int doc)
        {
            return this.pclass.Description() + '=' + StrVal(doc);
        }

        private readonly ConstKnnByteVectorValueSource pclass;
        public AnonymousFunctionValues(ConstKnnByteVectorValueSource pclass)
        {
            this.pclass = pclass;
        }
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        ConstKnnByteVectorValueSource other = (ConstKnnByteVectorValueSource)o;
        return Arrays.Equals(vector, other.vector);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(GetType().GetHashCode(), Arrays.GetHashCode(vector));
    }

    public override string Description()
    {
        return "ConstKnnByteVectorValueSource(" + Arrays.ToString(vector) + ')';
    }
}
