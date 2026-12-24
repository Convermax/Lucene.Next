using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <para>
/// <c>ReciprocalFloatFunction</c> implements a reciprocal function f(x) = a/(mx+b), based on
/// the float value of a field or function as exported by <c>Lucene.Queries.Function.ValueSource</c>. <br/>
/// When a and b are equal, and x&gt;=0, this function has a maximum value of 1 that drops as x
/// increases. Increasing the value of a and b together results in a movement of the entire function
/// to a flatter part of the curve.
/// </para>
/// <para>
/// These properties make this an idea function for boosting more recent documents.
/// </para>
/// <para>
/// Example:<c>recip(ms(NOW,mydatefield),3.16e-11,1,1)</c>
/// </para>
/// <para>
/// A multiplier of 3.16e-11 changes the units from milliseconds to years (since there are about
/// 3.16e10 milliseconds per year). Thus, a very recent date will yield a value close to 1/(0+1) or
/// 1, a date a year in the past will get a multiplier of about 1/(1+1) or 1/2, and date two years
/// old will yield 1/(2+1) or 1/3.
/// </para>
/// </summary>
/// <remarks>See <c>Lucene.Queries.Function.FunctionQuery</c></remarks>
public class ReciprocalFloatFunction : ValueSource
{
    protected readonly ValueSource source;
    protected readonly float m;
    protected readonly float a;
    protected readonly float b;
    /// <summary>
    /// f(source) = a/(m*float(source)+b)
    /// </summary>
    public ReciprocalFloatFunction(ValueSource source, float m, float a, float b)
    {
        this.source = source;
        this.m = m;
        this.a = a;
        this.b = b;
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        FunctionValues vals = source.GetValues(context, readerContext);
        return new AnonymousFloatDocValues(this, this, vals);
    }

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        public override float FloatVal(int doc)
        {
            return this.pclass.a / (this.pclass.m * vals.FloatVal(doc) + this.pclass.b);
        }

        public override bool Exists(int doc)
        {
            return vals.Exists(doc);
        }

        public override string ToString(int doc)
        {
            return JavaText.Format(this.pclass.a) + "/(" + JavaText.Format(this.pclass.m) + "*float(" + vals.ToString(doc) + ')' + '+' + JavaText.Format(this.pclass.b) + ')';
        }

        private readonly ReciprocalFloatFunction pclass;
        private readonly FunctionValues vals;
        public AnonymousFloatDocValues(ValueSource vs, ReciprocalFloatFunction pclass, FunctionValues vals) : base(vs)
        {
            this.pclass = pclass;
            this.vals = vals;
        }
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        source.CreateWeight(context, searcher);
    }

    public override string Description()
    {
        return JavaText.Format(a) + "/(" + JavaText.Format(m) + "*float(" + source.Description() + ")" + "+" + JavaText.Format(b) + ')';
    }

    public override int GetHashCode()
    {
        int h = FloatUtils.FloatToIntBits(a) + FloatUtils.FloatToIntBits(m);
        h ^= (h << 13) | (h >>> 20);
        return h + FloatUtils.FloatToIntBits(b) + source.GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (typeof(ReciprocalFloatFunction) != o.GetType())
            return false;
        ReciprocalFloatFunction other = (ReciprocalFloatFunction)o;
        return this.m == other.m && this.a == other.a && this.b == other.b && this.source.Equals(other.source);
    }
}
