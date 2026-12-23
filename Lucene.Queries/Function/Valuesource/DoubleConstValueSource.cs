using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Function.Docvalues;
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
using Number = System.DummyNumber;
using System.Globalization;

namespace Lucene.Queries.Function.Valuesource;
public class DoubleConstValueSource : ConstNumberSource
{
    internal readonly double constant;
    private readonly float fv;
    private readonly long lv;
    public DoubleConstValueSource(double constant)
    {
        this.constant = constant;
        this.fv = (float)(constant);
        this.lv = (long)(constant);
    }

    public override string Description()
    {
        return "const(" + constant + ")";
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return new AnonymousDoubleDocValues(this, this);
    }

    private sealed class AnonymousDoubleDocValues : DoubleDocValues
    {
        public override float FloatVal(int doc)
        {
            return this.pclass.fv;
        }

        public override int IntVal(int doc)
        {
            return (int)(this.pclass.lv);
        }

        public override long LongVal(int doc)
        {
            return this.pclass.lv;
        }

        public override double DoubleVal(int doc)
        {
            return this.pclass.constant;
        }

        public override string StrVal(int doc)
        {
            return Convert.ToString(this.pclass.constant, CultureInfo.InvariantCulture);
        }

        public override object ObjectVal(int doc)
        {
            return this.pclass.constant;
        }

        public override string ToString(int doc)
        {
            return this.pclass.Description();
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly DoubleConstValueSource pclass;
        public AnonymousDoubleDocValues(Lucene.Queries.Function.ValueSource vs, DoubleConstValueSource pclass) : base(vs)
        {
            this.pclass = pclass;
        }
    }

    public override int GetHashCode()
    {
        long bits = BitConversion.DoubleToRawInt64Bits(constant);
        return (int)((bits ^ (bits >>> 32)));
    }

    public override bool Equals(object o)
    {
        if (!(o is DoubleConstValueSource other))
            return false;
        return this.constant == other.constant;
    }

    public override int GetInt()
    {
        return (int)(lv);
    }

    public override long GetLong()
    {
        return lv;
    }

    public override float GetFloat()
    {
        return fv;
    }

    public override double GetDouble()
    {
        return constant;
    }

    public override Number GetNumber()
    {
        return constant;
    }

    public override bool GetBool()
    {
        return constant != 0;
    }
}