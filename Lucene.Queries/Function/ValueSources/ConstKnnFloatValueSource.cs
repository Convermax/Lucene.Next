using Lucene.Index;
using Lucene.Util;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Function that returns a constant float vector value for every document.
/// </summary>
public class ConstKnnFloatValueSource : ValueSource
{
    private readonly float[] vector;
    public ConstKnnFloatValueSource(float[] constVector)
    {
        this.vector = VectorUtil.CheckFinite(Objects.RequireNonNull(constVector, "constVector"));
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return new AnonymousFunctionValues(this);
    }

    private sealed class AnonymousFunctionValues : FunctionValues
    {
        public override float[] FloatVectorVal(int doc)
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

        private readonly ConstKnnFloatValueSource pclass;
        public AnonymousFunctionValues(ConstKnnFloatValueSource pclass)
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
        ConstKnnFloatValueSource other = (ConstKnnFloatValueSource)o;
        return Arrays.Equals(vector, other.vector);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(GetType().GetHashCode(), Arrays.GetHashCode(vector));
    }

    public override string Description()
    {
        return "ConstKnnFloatValueSource(" + Arrays.ToString(vector) + ')';
    }
}
