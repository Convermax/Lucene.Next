using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <c>LinearFloatFunction</c> implements a linear function over another <see cref="Lucene.Queries.Function.ValueSource"/>.
/// <br/>
/// Normally Used as an argument to a <c>Lucene.Queries.Function.FunctionQuery</c>
/// </summary>
public class LinearFloatFunction : ValueSource
{
    protected readonly ValueSource source;
    protected readonly float slope;
    protected readonly float intercept;
    public LinearFloatFunction(ValueSource source, float slope, float intercept)
    {
        this.source = source;
        this.slope = slope;
        this.intercept = intercept;
    }

    public override string Description()
    {
        return JavaText.Format(slope) + "*float(" + source.Description() + ")+" + JavaText.Format(intercept);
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
            return vals.FloatVal(doc) * this.pclass.slope + this.pclass.intercept;
        }

        public override bool Exists(int doc)
        {
            return vals.Exists(doc);
        }

        public override string ToString(int doc)
        {
            return JavaText.Format(this.pclass.slope) + "*float(" + vals.ToString(doc) + ")+" + JavaText.Format(this.pclass.intercept);
        }

        private readonly LinearFloatFunction pclass;
        private readonly FunctionValues vals;
        public AnonymousFloatDocValues(ValueSource vs, LinearFloatFunction pclass, FunctionValues vals) : base(vs)
        {
            this.pclass = pclass;
            this.vals = vals;
        }
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        source.CreateWeight(context, searcher);
    }

    public override int GetHashCode()
    {
        int h = FloatUtils.FloatToIntBits(slope);
        h = (h >>> 2) | (h << 30);
        h += FloatUtils.FloatToIntBits(intercept);
        h ^= (h << 14) | (h >>> 19);
        return h + source.GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (typeof(LinearFloatFunction) != o.GetType())
            return false;
        LinearFloatFunction other = (LinearFloatFunction)o;
        return this.slope == other.slope && this.intercept == other.intercept && this.source.Equals(other.source);
    }
}
