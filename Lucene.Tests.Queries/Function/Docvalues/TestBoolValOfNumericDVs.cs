using Lucene.Queries.Function;
using Lucene.Tests.Util;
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
public class TestBoolValOfNumericDVs : LuceneTestCase
{
    public virtual void Test()
    {
        Check(true);
        Check(false);
    }

    public virtual void Check(bool expected)
    {
        // create "constant" based instances of each superclass that should returned the expected value
        // based on
        // the constant used
        FunctionValues[] values = new FunctionValues[]
        {
            new AnonymousFloatDocValues(null, expected),
            new AnonymousDoubleDocValues(null, expected),
            new AnonymousIntDocValues(null, expected),
            new AnonymousLongDocValues(null, expected)
        };
        foreach (FunctionValues fv in values)
        {
            // docId is irrelevant since all of our FunctionValues return a constant value.
            AssertEquals(fv.GetType().GetSuperclass().ToString(), expected, fv.BoolVal(123));
        }
    }

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        public override float FloatVal(int doc)
        {
            return expected ? float.MinValue : 0.0F;
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly bool expected;
        public AnonymousFloatDocValues(Lucene.Queries.Function.ValueSource vs, bool expected) : base(vs)
        {
            this.expected = expected;
        }
    }

    private sealed class AnonymousDoubleDocValues : DoubleDocValues
    {
        public override double DoubleVal(int doc)
        {
            return expected ? double.MinValue : 0.0D;
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly bool expected;
        public AnonymousDoubleDocValues(Lucene.Queries.Function.ValueSource vs, bool expected) : base(vs)
        {
            this.expected = expected;
        }
    }

    private sealed class AnonymousIntDocValues : IntDocValues
    {
        public override int IntVal(int doc)
        {
            return expected ? 1 : 0;
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly bool expected;
        public AnonymousIntDocValues(Lucene.Queries.Function.ValueSource vs, bool expected) : base(vs)
        {
            this.expected = expected;
        }
    }

    private sealed class AnonymousLongDocValues : LongDocValues
    {
        public override long LongVal(int doc)
        {
            return expected ? 1L : 0L;
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly bool expected;
        public AnonymousLongDocValues(Lucene.Queries.Function.ValueSource vs, bool expected) : base(vs)
        {
            this.expected = expected;
        }
    }
}