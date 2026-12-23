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
public abstract class IntDocValues : FunctionValues
{
    protected readonly ValueSource vs;
    public IntDocValues(ValueSource vs)
    {
        this.vs = vs;
    }

    public override byte ByteVal(int doc)
    {
        return (byte)(IntVal(doc));
    }

    public override short ShortVal(int doc)
    {
        return (short)(IntVal(doc));
    }

    public override float FloatVal(int doc)
    {
        return (float)(IntVal(doc));
    }

    public abstract override int IntVal(int doc);
    public override long LongVal(int doc)
    {
        return (long)(IntVal(doc));
    }

    public override double DoubleVal(int doc)
    {
        return (double)(IntVal(doc));
    }

    public override string StrVal(int doc)
    {
        return Convert.ToString(IntVal(doc), CultureInfo.InvariantCulture);
    }

    public override object ObjectVal(int doc)
    {
        return Exists(doc) ? IntVal(doc) : null;
    }

    public override string ToString(int doc)
    {
        return vs.Description() + '=' + StrVal(doc);
    }

    public override ValueSourceScorer GetRangeScorer(LeafReaderContext readerContext, string lowerVal, string upperVal, bool includeLower, bool includeUpper)
    {
        int lower, upper;
        if (lowerVal == null)
        {
            lower = int.MinValue;
        }
        else
        {
            lower = int.Parse(lowerVal, CultureInfo.InvariantCulture);
            if (!includeLower && lower < int.MaxValue)
                lower++;
        }

        if (upperVal == null)
        {
            upper = int.MaxValue;
        }
        else
        {
            upper = int.Parse(upperVal, CultureInfo.InvariantCulture);
            if (!includeUpper && upper > int.MinValue)
                upper--;
        }

        int ll = lower;
        int uu = upper;
        return new AnonymousValueSourceScorer(readerContext, this, this, ll, uu);
    }

    private sealed class AnonymousValueSourceScorer : ValueSourceScorer
    {
        public override bool Matches(int doc)
        {
            if (!this.pclass.Exists(doc))
                return false;
            int val = this.pclass.IntVal(doc);
            return val >= ll && val <= uu;
        }

        private readonly Lucene.Index.LeafReaderContext readerContext;
        private readonly Lucene.Queries.Function.FunctionValues values;
        private readonly IntDocValues pclass;
        private readonly int ll;
        private readonly int uu;
        public AnonymousValueSourceScorer(Lucene.Index.LeafReaderContext readerContext, Lucene.Queries.Function.FunctionValues values, IntDocValues pclass, int ll, int uu) : base(readerContext, values)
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
        private readonly MutableValueInt mval = new MutableValueInt();
        public override MutableValue GetValue()
        {
            return mval;
        }

        public override void FillValue(int doc)
        {
            mval.value = this.pclass.IntVal(doc);
            mval.exists = this.pclass.Exists(doc);
        }

        private readonly IntDocValues pclass;
        public AnonymousValueFiller(IntDocValues pclass)
        {
            this.pclass = pclass;
        }
    }
}