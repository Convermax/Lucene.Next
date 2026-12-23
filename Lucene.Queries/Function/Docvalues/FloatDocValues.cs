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
public abstract class FloatDocValues : FunctionValues
{
    protected readonly ValueSource vs;
    public FloatDocValues(ValueSource vs)
    {
        this.vs = vs;
    }

    public override byte ByteVal(int doc)
    {
        return (byte)(int)(FloatVal(doc));
    }

    public override short ShortVal(int doc)
    {
        return (short)(int)(FloatVal(doc));
    }

    public abstract override float FloatVal(int doc);
    public override int IntVal(int doc)
    {
        return (int)(FloatVal(doc));
    }

    public override long LongVal(int doc)
    {
        return (long)(FloatVal(doc));
    }

    public override bool BoolVal(int doc)
    {
        return FloatVal(doc) != 0.0F;
    }

    public override double DoubleVal(int doc)
    {
        return (double)(FloatVal(doc));
    }

    public override string StrVal(int doc)
    {
        return Convert.ToString(FloatVal(doc), CultureInfo.InvariantCulture);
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