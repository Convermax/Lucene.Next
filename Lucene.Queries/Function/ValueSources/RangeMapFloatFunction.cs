using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <c>RangeMapFloatFunction</c> implements a map function over another <see cref="Lucene.Queries.Function.ValueSource"/>
/// whose values fall within min and max inclusive to target. <br/>
/// Normally Used as an argument to a <c>Lucene.Queries.Function.FunctionQuery</c>
/// </summary>
public class RangeMapFloatFunction : ValueSource
{
    protected readonly ValueSource source;
    protected readonly float min;
    protected readonly float max;
    protected readonly ValueSource target;
    protected readonly ValueSource defaultVal;
    public RangeMapFloatFunction(ValueSource source, float min, float max, float target, float? def) : this(source, min, max, new ConstValueSource(target), def == null ? null : new ConstValueSource(def.Value))
    {
    }

    public RangeMapFloatFunction(ValueSource source, float min, float max, ValueSource target, ValueSource def)
    {
        this.source = source;
        this.min = min;
        this.max = max;
        this.target = target;
        this.defaultVal = def;
    }

    public override string Description()
    {
        return "map(" + source.Description() + "," + JavaText.Format(min) + "," + JavaText.Format(max) + "," + target.Description() + "," + (defaultVal == null ? "null" : defaultVal.Description()) + ")";
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        FunctionValues vals = source.GetValues(context, readerContext);
        FunctionValues targets = target.GetValues(context, readerContext);
        FunctionValues defaults = (this.defaultVal == null) ? null : defaultVal.GetValues(context, readerContext);
        return new AnonymousFloatDocValues(this, this, vals, targets, defaults);
    }

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        public override float FloatVal(int doc)
        {
            float val = vals.FloatVal(doc);
            return (val >= this.pclass.min && val <= this.pclass.max) ? targets.FloatVal(doc) : (this.pclass.defaultVal == null ? val : defaults.FloatVal(doc));
        }

        public override string ToString(int doc)
        {
            return "map(" + vals.ToString(doc) + ",min=" + JavaText.Format(this.pclass.min) + ",max=" + JavaText.Format(this.pclass.max) + ",target=" + targets.ToString(doc) + ",defaultVal=" + (defaults == null ? "null" : defaults.ToString(doc)) + ")";
        }

        private readonly RangeMapFloatFunction pclass;
        private readonly FunctionValues vals;
        private readonly FunctionValues targets;
        private readonly FunctionValues defaults;
        public AnonymousFloatDocValues(ValueSource vs, RangeMapFloatFunction pclass, FunctionValues vals, FunctionValues targets, FunctionValues defaults) : base(vs)
        {
            this.pclass = pclass;
            this.vals = vals;
            this.targets = targets;
            this.defaults = defaults;
        }
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        source.CreateWeight(context, searcher);
    }

    public override int GetHashCode()
    {
        int h = source.GetHashCode();
        h ^= (h << 10) | (h >>> 23);
        h += FloatUtils.FloatToIntBits(min);
        h ^= (h << 14) | (h >>> 19);
        h += FloatUtils.FloatToIntBits(max);
        h += target.GetHashCode();
        if (defaultVal != null)
        {
            h += defaultVal.GetHashCode();
        }

        return h;
    }

    public override bool Equals(object o)
    {
        if (typeof(RangeMapFloatFunction) != o.GetType())
            return false;
        RangeMapFloatFunction other = (RangeMapFloatFunction)o;
        return this.min == other.min && this.max == other.max && this.target.Equals(other.target) && this.source.Equals(other.source) && (this.defaultVal == other.defaultVal || (this.defaultVal != null && this.defaultVal.Equals(other.defaultVal)));
    }
}
