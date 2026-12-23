using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Util.Mutable;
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
using System.Globalization;

namespace Lucene.Queries.Function.Docvalues;
public abstract class DoubleDocValues : FunctionValues
{
    protected readonly ValueSource vs;
    public DoubleDocValues(ValueSource vs)
    {
        this.vs = vs;
    }

    public override byte ByteVal(int doc)
    {
        return (byte)(int)(DoubleVal(doc));
    }

    public override short ShortVal(int doc)
    {
        return (short)(int)(DoubleVal(doc));
    }

    public override float FloatVal(int doc)
    {
        return (float)(DoubleVal(doc));
    }

    public override int IntVal(int doc)
    {
        return (int)(DoubleVal(doc));
    }

    public override long LongVal(int doc)
    {
        return (long)(DoubleVal(doc));
    }

    public override bool BoolVal(int doc)
    {
        return DoubleVal(doc) != 0;
    }

    public abstract override double DoubleVal(int doc);
    public override string StrVal(int doc)
    {
        return Convert.ToString(DoubleVal(doc), CultureInfo.InvariantCulture);
    }

    public override object ObjectVal(int doc)
    {
        return Exists(doc) ? DoubleVal(doc) : null;
    }

    public override string ToString(int doc)
    {
        return vs.Description() + '=' + StrVal(doc);
    }

    public override ValueSourceScorer GetRangeScorer(LeafReaderContext readerContext, string lowerVal, string upperVal, bool includeLower, bool includeUpper)
    {
        double lower, upper;
        if (lowerVal == null)
        {
            lower = double.NegativeInfinity;
        }
        else
        {
            lower = double.Parse(lowerVal, System.Globalization.CultureInfo.InvariantCulture);
        }

        if (upperVal == null)
        {
            upper = double.PositiveInfinity;
        }
        else
        {
            upper = double.Parse(upperVal, System.Globalization.CultureInfo.InvariantCulture);
        }

        double l = lower;
        double u = upper;
        if (includeLower && includeUpper)
        {
            return new AnonymousValueSourceScorer(readerContext, this, this, l, u);
        }
        else if (includeLower && !includeUpper)
        {
            return new AnonymousValueSourceScorer1(readerContext, this, this, l, u);
        }
        else if (!includeLower && includeUpper)
        {
            return new AnonymousValueSourceScorer2(readerContext, this, this, l, u);
        }
        else
        {
            return new AnonymousValueSourceScorer3(readerContext, this, this, l, u);
        }
    }

    private sealed class AnonymousValueSourceScorer : ValueSourceScorer
    {
        public override bool Matches(int doc)
        {
            if (!this.pclass.Exists(doc))
                return false;
            double docVal = this.pclass.DoubleVal(doc);
            return docVal >= l && docVal <= u;
        }

        private readonly Lucene.Index.LeafReaderContext readerContext;
        private readonly Lucene.Queries.Function.FunctionValues values;
        private readonly DoubleDocValues pclass;
        private readonly double l;
        private readonly double u;
        public AnonymousValueSourceScorer(Lucene.Index.LeafReaderContext readerContext, Lucene.Queries.Function.FunctionValues values, DoubleDocValues pclass, double l, double u) : base(readerContext, values)
        {
            this.readerContext = readerContext;
            this.pclass = pclass;
            this.l = l;
            this.u = u;
        }
    }

    private sealed class AnonymousValueSourceScorer1 : ValueSourceScorer
    {
        public override bool Matches(int doc)
        {
            if (!this.pclass.Exists(doc))
                return false;
            double docVal = this.pclass.DoubleVal(doc);
            return docVal >= l && docVal < u;
        }

        private readonly Lucene.Index.LeafReaderContext readerContext;
        private readonly Lucene.Queries.Function.FunctionValues values;
        private readonly DoubleDocValues pclass;
        private readonly double l;
        private readonly double u;
        public AnonymousValueSourceScorer1(Lucene.Index.LeafReaderContext readerContext, Lucene.Queries.Function.FunctionValues values, DoubleDocValues pclass, double l, double u) : base(readerContext, values)
        {
            this.readerContext = readerContext;
            this.pclass = pclass;
            this.l = l;
            this.u = u;
        }
    }

    private sealed class AnonymousValueSourceScorer2 : ValueSourceScorer
    {
        public override bool Matches(int doc)
        {
            if (!this.pclass.Exists(doc))
                return false;
            double docVal = this.pclass.DoubleVal(doc);
            return docVal > l && docVal <= u;
        }

        private readonly Lucene.Index.LeafReaderContext readerContext;
        private readonly Lucene.Queries.Function.FunctionValues values;
        private readonly DoubleDocValues pclass;
        private readonly double l;
        private readonly double u;
        public AnonymousValueSourceScorer2(Lucene.Index.LeafReaderContext readerContext, Lucene.Queries.Function.FunctionValues values, DoubleDocValues pclass, double l, double u) : base(readerContext, values)
        {
            this.readerContext = readerContext;
            this.pclass = pclass;
            this.l = l;
            this.u = u;
        }
    }

    private sealed class AnonymousValueSourceScorer3 : ValueSourceScorer
    {
        public override bool Matches(int doc)
        {
            if (!this.pclass.Exists(doc))
                return false;
            double docVal = this.pclass.DoubleVal(doc);
            return docVal > l && docVal < u;
        }

        private readonly Lucene.Index.LeafReaderContext readerContext;
        private readonly Lucene.Queries.Function.FunctionValues values;
        private readonly DoubleDocValues pclass;
        private readonly double l;
        private readonly double u;
        public AnonymousValueSourceScorer3(Lucene.Index.LeafReaderContext readerContext, Lucene.Queries.Function.FunctionValues values, DoubleDocValues pclass, double l, double u) : base(readerContext, values)
        {
            this.readerContext = readerContext;
            this.pclass = pclass;
            this.l = l;
            this.u = u;
        }
    }

    public override ValueFiller GetValueFiller()
    {
        return new AnonymousValueFiller(this);
    }

    private sealed class AnonymousValueFiller : ValueFiller
    {
        private readonly MutableValueDouble mval = new MutableValueDouble();
        public override MutableValue GetValue()
        {
            return mval;
        }

        public override void FillValue(int doc)
        {
            mval.value = this.pclass.DoubleVal(doc);
            mval.exists = this.pclass.Exists(doc);
        }

        private readonly DoubleDocValues pclass;
        public AnonymousValueFiller(DoubleDocValues pclass)
        {
            this.pclass = pclass;
        }
    }
}