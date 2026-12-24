using Lucene.Util.Mutable;

namespace Lucene.Queries.Function.DocValues;

/// <summary>
/// Abstract <see cref="Lucene.Queries.Function.FunctionValues"/> implementation which supports retrieving float values.
/// Implementations can control how the float values are loaded through <c>FloatVal(int)</c>}
/// </summary>
public abstract class FloatDocValues : FunctionValues
{
    protected readonly ValueSource vs;
    public FloatDocValues(ValueSource vs)
    {
        this.vs = vs;
    }

    public override byte ByteVal(int doc)
    {
        return (byte)(int)FloatVal(doc);
    }

    public override short ShortVal(int doc)
    {
        return (short)(int)FloatVal(doc);
    }

    public abstract override float FloatVal(int doc);
    public override int IntVal(int doc)
    {
        return (int)FloatVal(doc);
    }

    public override long LongVal(int doc)
    {
        return (long)FloatVal(doc);
    }

    public override bool BoolVal(int doc)
    {
        return FloatVal(doc) != 0.0F;
    }

    public override double DoubleVal(int doc)
    {
        return (double)FloatVal(doc);
    }

    public override string StrVal(int doc)
    {
        return JavaText.Format(FloatVal(doc));
    }

    public override object ObjectVal(int doc)
    {
        return Exists(doc) ? FloatVal(doc) : null;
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
        private readonly MutableValueFloat mval = new MutableValueFloat();
        public override MutableValue GetValue()
        {
            return mval;
        }

        public override void FillValue(int doc)
        {
            mval.value = this.pclass.FloatVal(doc);
            mval.exists = this.pclass.Exists(doc);
        }

        private readonly FloatDocValues pclass;
        public AnonymousValueFiller(FloatDocValues pclass)
        {
            this.pclass = pclass;
        }
    }
}
