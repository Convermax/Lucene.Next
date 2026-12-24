using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <para>
/// Scales values to be between min and max.
/// </para>
/// <para>
/// This implementation currently traverses all of the source values to obtain their min and max.
/// </para>
/// <para>
/// This implementation currently cannot distinguish when documents have been deleted or documents
/// that have no value, and 0.0 values will be used for these cases. This means that if values are
/// normally all greater than 0.0, one can still end up with 0.0 as the min value to map from. In
/// these cases, an appropriate map() function could be used as a workaround to change 0.0 to a value
/// in the real range.
/// </para>
/// </summary>
public class ScaleFloatFunction : ValueSource
{
    protected readonly ValueSource source;
    protected readonly float min;
    protected readonly float max;
    public ScaleFloatFunction(ValueSource source, float min, float max)
    {
        this.source = source;
        this.min = min;
        this.max = max;
    }

    public override string Description()
    {
        return "scale(" + source.Description() + "," + JavaText.Format(min) + "," + JavaText.Format(max) + ")";
    }

    private class ScaleInfo
    {
        internal float minVal;
        internal float maxVal;
    }

    private ScaleInfo CreateScaleInfo(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        IList<LeafReaderContext> leaves = ReaderUtil.GetTopLevelContext(readerContext).Leaves();
        float minVal = float.PositiveInfinity;
        float maxVal = float.NegativeInfinity;
        foreach (LeafReaderContext leaf in leaves)
        {
            int maxDoc = leaf.Reader().MaxDoc();
            FunctionValues vals = source.GetValues(context, leaf);
            for (int i = 0; i < maxDoc; i++)
            {
                if (!vals.Exists(i))
                {
                    continue;
                }

                float val = vals.FloatVal(i);
                if ((FloatUtils.FloatToRawIntBits(val) & (0xff << 23)) == 0xff << 23)
                {
                    // if the exponent in the float is all ones, then this is +Inf, -Inf or NaN
                    // which don't make sense to factor into the scale function
                    continue;
                }

                if (val < minVal)
                {
                    minVal = val;
                }

                if (val > maxVal)
                {
                    maxVal = val;
                }
            }
        }

        if (minVal == float.PositiveInfinity)
        {
            // must have been an empty index
            minVal = maxVal = 0;
        }

        ScaleInfo scaleInfo = new ScaleInfo();
        scaleInfo.minVal = minVal;
        scaleInfo.maxVal = maxVal;
        context.Put(this, scaleInfo);
        return scaleInfo;
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        ScaleInfo? scaleInfo = (ScaleInfo?)context.GetValueOrDefaultNullable(this);
        if (scaleInfo == null)
        {
            scaleInfo = CreateScaleInfo(context, readerContext);
        }

        float scale = (scaleInfo.maxVal - scaleInfo.minVal == 0) ? 0 : (max - min) / (scaleInfo.maxVal - scaleInfo.minVal);
        float minSource = scaleInfo.minVal;
        float maxSource = scaleInfo.maxVal;
        FunctionValues vals = source.GetValues(context, readerContext);
        return new AnonymousFloatDocValues(this, this, vals, minSource, scale, maxSource);
    }

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        public override bool Exists(int doc)
        {
            return vals.Exists(doc);
        }

        public override float FloatVal(int doc)
        {
            return (vals.FloatVal(doc) - minSource) * scale + this.pclass.min;
        }

        public override string ToString(int doc)
        {
            return "scale(" + vals.ToString(doc) + ",toMin=" + JavaText.Format(this.pclass.min) + ",toMax=" + JavaText.Format(this.pclass.max) + ",fromMin=" + JavaText.Format(minSource) + ",fromMax=" + JavaText.Format(maxSource) + ")";
        }

        private readonly ScaleFloatFunction pclass;
        private readonly FunctionValues vals;
        private readonly float minSource;
        private readonly float scale;
        private readonly float maxSource;
        public AnonymousFloatDocValues(ValueSource vs, ScaleFloatFunction pclass, FunctionValues vals, float minSource, float scale, float maxSource) : base(vs)
        {
            this.pclass = pclass;
            this.vals = vals;
            this.minSource = minSource;
            this.scale = scale;
            this.maxSource = maxSource;
        }
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        source.CreateWeight(context, searcher);
    }

    public override int GetHashCode()
    {
        int h = FloatUtils.FloatToIntBits(min);
        h = h * 29;
        h += FloatUtils.FloatToIntBits(max);
        h = h * 29;
        h += source.GetHashCode();
        return h;
    }

    public override bool Equals(object o)
    {
        if (typeof(ScaleFloatFunction) != o.GetType())
            return false;
        ScaleFloatFunction other = (ScaleFloatFunction)o;
        return this.min == other.min && this.max == other.max && this.source.Equals(other.source);
    }
}
