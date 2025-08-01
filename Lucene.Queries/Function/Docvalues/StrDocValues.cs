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
public abstract class StrDocValues : FunctionValues
{
    protected readonly ValueSource vs;
    public StrDocValues(ValueSource vs)
    {
        this.vs = vs;
    }

    public abstract override string StrVal(int doc);
    public override object ObjectVal(int doc)
    {
        return Exists(doc) ? StrVal(doc) : null;
    }

    public override bool BoolVal(int doc)
    {
        return Exists(doc);
    }

    public override string ToString(int doc)
    {
        return vs.Description() + "='" + StrVal(doc) + "'";
    }

    public override ValueFiller GetValueFiller()
    {
        return new AnonymousValueFiller(this);
    }

    private sealed class AnonymousValueFiller : ValueFiller
    {
        private readonly MutableValueStr mval = new MutableValueStr();
        private readonly StrDocValues pclass;

        public AnonymousValueFiller(StrDocValues pclass)
        {
            this.pclass = pclass;
        }

        public override MutableValue GetValue()
        {
            return mval;
        }

        public override void FillValue(int doc)
        {
            mval.exists = this.pclass.BytesVal(doc, mval.value);
        }

        private readonly StrDocValues pclass;
        public AnonymousValueFiller(StrDocValues pclass)
        {
            this.pclass = pclass;
        }
    }
}