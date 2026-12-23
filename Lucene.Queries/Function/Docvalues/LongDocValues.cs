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
public abstract class LongDocValues : FunctionValues
{
    protected readonly ValueSource vs;
    public LongDocValues(ValueSource vs)
    {
        this.vs = vs;
    }

    public override byte ByteVal(int doc)
    {
        return (byte)(LongVal(doc));
    }

    public override short ShortVal(int doc)
    {
        return (short)(LongVal(doc));
    }

    public override float FloatVal(int doc)
    {
        return (float)(LongVal(doc));
    }

    public override int IntVal(int doc)
    {
        return (int)(LongVal(doc));
    }

    public abstract override long LongVal(int doc);
    public override double DoubleVal(int doc)
    {
        return (double)(LongVal(doc));
    }

    public override bool BoolVal(int doc)
    {
        return LongVal(doc) != 0;
    }

    public override string StrVal(int doc)
    {
        return Convert.ToString(LongVal(doc), CultureInfo.InvariantCulture);
    }

    public override object ObjectVal(int doc)
    {
        return Exists(doc) ? LongVal(doc) : null;
    }

    public override string ToString(int doc)
    {
        return vs.Description() + '=' + StrVal(doc);
    }

    protected virtual long ExternalToLong(string extVal)
    {
        return long.Parse(extVal, CultureInfo.InvariantCulture);
    }

    public override ValueSourceScorer GetRangeScorer(LeafReaderContext readerContext, string lowerVal, string upperVal, bool includeLower, bool includeUpper)
    {
        long lower, upper;
        if (lowerVal == null)
        {
            lower = long.MinValue;
        }
        else
        {
            lower = ExternalToLong(lowerVal);
            if (!includeLower && lower < long.MaxValue)
                lower++;
        }

        if (upperVal == null)
        {
            upper = long.MaxValue;
        }
        else
        {
            upper = ExternalToLong(upperVal);
            if (!includeUpper && upper > long.MinValue)
                upper--;
        }

        long ll = lower;
        long uu = upper;
        return new AnonymousValueSourceScorer(readerContext, this, this, ll, uu);
    }

    private sealed class AnonymousValueSourceScorer : ValueSourceScorer
    {
        public override bool Matches(int doc)
        {
            if (!this.pclass.Exists(doc))
                return false;
            long val = this.pclass.LongVal(doc);
            return val >= ll && val <= uu;
        }

        private readonly Lucene.Index.LeafReaderContext readerContext;
        private readonly Lucene.Queries.Function.FunctionValues values;
        private readonly LongDocValues pclass;
        private readonly long ll;
        private readonly long uu;
        public AnonymousValueSourceScorer(Lucene.Index.LeafReaderContext readerContext, Lucene.Queries.Function.FunctionValues values, LongDocValues pclass, long ll, long uu) : base(readerContext, values)
        {
            this.readerContext = readerContext;
            this.pclass = pclass;
            this.ll = ll;
            this.uu = uu;
        }
    }

    public override ValueFiller GetValueFiller()
    {
        return new AnonymousValueFiller(this);
    }

    private sealed class AnonymousValueFiller : ValueFiller
    {
        private readonly MutableValueLong mval = new MutableValueLong();
        public override MutableValue GetValue()
        {
            return mval;
        }

        public override void FillValue(int doc)
        {
            mval.value = this.pclass.LongVal(doc);
            mval.exists = this.pclass.Exists(doc);
        }

        private readonly LongDocValues pclass;
        public AnonymousValueFiller(LongDocValues pclass)
        {
            this.pclass = pclass;
        }
    }
}