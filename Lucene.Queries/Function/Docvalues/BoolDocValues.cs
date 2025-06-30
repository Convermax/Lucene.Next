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

namespace Lucene.Queries.Function.Docvalues;
public abstract class BoolDocValues : FunctionValues
{
    protected readonly ValueSource vs;
    public BoolDocValues(ValueSource vs)
    {
        this.vs = vs;
    }

    public abstract override bool BoolVal(int doc);
    public override byte ByteVal(int doc)
    {
        return BoolVal(doc) ? (byte)(1) : (byte)(0);
    }

    public override short ShortVal(int doc)
    {
        return BoolVal(doc) ? (short)(1) : (short)(0);
    }

    public override float FloatVal(int doc)
    {
        return BoolVal(doc) ? (float)(1) : (float)(0);
    }

    public override int IntVal(int doc)
    {
        return BoolVal(doc) ? 1 : 0;
    }

    public override long LongVal(int doc)
    {
        return BoolVal(doc) ? (long)(1) : (long)(0);
    }

    public override double DoubleVal(int doc)
    {
        return BoolVal(doc) ? (double)(1) : (double)(0);
    }

    public override string StrVal(int doc)
    {
        return Convert.ToString(BoolVal(doc));
    }

    public override object ObjectVal(int doc)
    {
        return Exists(doc) ? BoolVal(doc) : null;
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
        private readonly MutableValueBool mval = new MutableValueBool();
        public override MutableValue GetValue()
        {
            return mval;
        }

        public override void FillValue(int doc)
        {
            mval.value = this.pclass.BoolVal(doc);
            mval.exists = this.pclass.Exists(doc);
        }

        private readonly BoolDocValues pclass;
        public AnonymousValueFiller(BoolDocValues pclass)
        {
            this.pclass = pclass;
        }
    }
}