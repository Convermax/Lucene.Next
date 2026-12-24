using Lucene.Util.Mutable;

namespace Lucene.Queries.Function.DocValues;

/// <summary>
/// Abstract <see cref="Lucene.Queries.Function.FunctionValues"/> implementation which supports retrieving boolean values.
/// Implementations can control how the boolean values are loaded through <c>BoolVal(int)</c>}
/// </summary>
public abstract class BoolDocValues : FunctionValues
{
    protected readonly ValueSource vs;
    public BoolDocValues(ValueSource vs)
    {
        this.vs = vs;
    }

    public abstract override bool BoolVal(int doc);
    public override byte ByteVal(int doc)
    {
        return BoolVal(doc) ? (byte)1 : (byte)0;
    }

    public override short ShortVal(int doc)
    {
        return BoolVal(doc) ? (short)1 : (short)0;
    }

    public override float FloatVal(int doc)
    {
        return BoolVal(doc) ? (float)1 : (float)0;
    }

    public override int IntVal(int doc)
    {
        return BoolVal(doc) ? 1 : 0;
    }

    public override long LongVal(int doc)
    {
        return BoolVal(doc) ? (long)1 : (long)0;
    }

    public override double DoubleVal(int doc)
    {
        return BoolVal(doc) ? (double)1 : (double)0;
    }

    public override string StrVal(int doc)
    {
        return JavaText.Format(BoolVal(doc));
    }

    public override object ObjectVal(int doc)
    {
        return Exists(doc) ? BoolVal(doc) : null;
    }

    public override string ToString(int doc)
    {
        return vs.Description() + '=' + StrVal(doc);
    }

    public override ValueFiller GetValueFiller()
    {
        return new AnonymousValueFiller(this);
    }

    private sealed class AnonymousValueFiller : ValueFiller
    {
        private readonly MutableValueBool mval = new MutableValueBool();
        public override MutableValue GetValue()
        {
            return mval;
        }

        public override void FillValue(int doc)
        {
            mval.value = this.pclass.BoolVal(doc);
            mval.exists = this.pclass.Exists(doc);
        }

        private readonly BoolDocValues pclass;
        public AnonymousValueFiller(BoolDocValues pclass)
        {
            this.pclass = pclass;
        }
    }
}
