using Lucene.Util.Mutable;

namespace Lucene.Queries.Function.DocValues;

/// <summary>
/// Abstract <see cref="Lucene.Queries.Function.FunctionValues"/> implementation which supports retrieving String values.
/// Implementations can control how the String values are loaded through <c>StrVal(int)</c>}
/// </summary>
public abstract class StrDocValues : FunctionValues
{
    protected readonly ValueSource vs;
    public StrDocValues(ValueSource vs)
    {
        this.vs = vs;
    }

    public abstract override string StrVal(int doc);
    public override object ObjectVal(int doc)
    {
        return Exists(doc) ? StrVal(doc) : null;
    }

    public override bool BoolVal(int doc)
    {
        return Exists(doc);
    }

    public override string ToString(int doc)
    {
        return vs.Description() + "='" + StrVal(doc) + "'";
    }

    public override ValueFiller GetValueFiller()
    {
        return new AnonymousValueFiller(this);
    }

    private sealed class AnonymousValueFiller : ValueFiller
    {
        private readonly MutableValueStr mval = new MutableValueStr();
        private readonly StrDocValues pclass;

        public AnonymousValueFiller(StrDocValues pclass)
        {
            this.pclass = pclass;
        }

        public override MutableValue GetValue()
        {
            return mval;
        }

        public override void FillValue(int doc)
        {
            mval.exists = this.pclass.BytesVal(doc, mval.value);
        }
    }
}
