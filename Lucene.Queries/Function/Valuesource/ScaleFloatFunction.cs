using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
using Lucene.Search;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queries.Function.Valuesource;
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
        ScaleInfo? scaleInfo = (ScaleInfo?)(context.GetValueOrDefaultNullable(this));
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

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly ScaleFloatFunction pclass;
        private readonly FunctionValues vals;
        private readonly float minSource;
        private readonly float scale;
        private readonly float maxSource;
        public AnonymousFloatDocValues(Lucene.Queries.Function.ValueSource vs, ScaleFloatFunction pclass, FunctionValues vals, float minSource, float scale, float maxSource) : base(vs)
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
        ScaleFloatFunction other = (ScaleFloatFunction)(o);
        return this.min == other.min && this.max == other.max && this.source.Equals(other.source);
    }
}