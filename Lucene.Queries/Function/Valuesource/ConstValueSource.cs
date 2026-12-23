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

namespace Lucene.Queries.Function.Valuesource;
public class ConstValueSource : ConstNumberSource
{
    internal readonly float constant;
    private readonly double dv;
    public ConstValueSource(float constant)
    {
        this.constant = constant;
        this.dv = constant;
    }

    public override string Description()
    {
        return "const(" + JavaText.Format(constant) + ")";
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        return new AnonymousFloatDocValues(this, this);
    }

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        public override float FloatVal(int doc)
        {
            return this.pclass.constant;
        }

        public override int IntVal(int doc)
        {
            return (int)(this.pclass.constant);
        }

        public override long LongVal(int doc)
        {
            return (long)(this.pclass.constant);
        }

        public override double DoubleVal(int doc)
        {
            return this.pclass.dv;
        }

        public override string ToString(int doc)
        {
            return this.pclass.Description();
        }

        public override object ObjectVal(int doc)
        {
            return this.pclass.constant;
        }

        public override bool BoolVal(int doc)
        {
            return this.pclass.constant != 0.0F;
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly ConstValueSource pclass;
        public AnonymousFloatDocValues(Lucene.Queries.Function.ValueSource vs, ConstValueSource pclass) : base(vs)
        {
            this.pclass = pclass;
        }
    }

    public override int GetHashCode()
    {
        return FloatUtils.FloatToIntBits(constant) * 31;
    }

    public override bool Equals(object o)
    {
        if (!(o is ConstValueSource other))
            return false;
        return this.constant == other.constant;
    }

    public override int GetInt()
    {
        return (int)(constant);
    }

    public override long GetLong()
    {
        return (long)(constant);
    }

    public override float GetFloat()
    {
        return constant;
    }

    public override double GetDouble()
    {
        return dv;
    }

    public override Number GetNumber()
    {
        return constant;
    }

    public override bool GetBool()
    {
        return constant != 0.0F;
    }
}