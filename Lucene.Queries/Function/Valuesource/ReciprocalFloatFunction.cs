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
using System.Globalization;

namespace Lucene.Queries.Function.Valuesource;
public class ReciprocalFloatFunction : ValueSource
{
    protected readonly ValueSource source;
    protected readonly float m;
    protected readonly float a;
    protected readonly float b;
    /// <summary>
    /// f(source) = a/(m*float(source)+b)
    /// </summary>
    public ReciprocalFloatFunction(ValueSource source, float m, float a, float b)
    {
        this.source = source;
        this.m = m;
        this.a = a;
        this.b = b;
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        FunctionValues vals = source.GetValues(context, readerContext);
        return new AnonymousFloatDocValues(this, this, vals);
    }

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        public override float FloatVal(int doc)
        {
            return this.pclass.a / (this.pclass.m * vals.FloatVal(doc) + this.pclass.b);
        }

        public override bool Exists(int doc)
        {
            return vals.Exists(doc);
        }

        public override string ToString(int doc)
        {
            return Convert.ToString(this.pclass.a, CultureInfo.InvariantCulture) + "/(" + this.pclass.m.ToString(CultureInfo.InvariantCulture) + "*float(" + vals.ToString(doc) + ')' + '+' + this.pclass.b.ToString(CultureInfo.InvariantCulture) + ')';
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly ReciprocalFloatFunction pclass;
        private readonly FunctionValues vals;
        public AnonymousFloatDocValues(Lucene.Queries.Function.ValueSource vs, ReciprocalFloatFunction pclass, FunctionValues vals) : base(vs)
        {
            this.pclass = pclass;
            this.vals = vals;
        }
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        source.CreateWeight(context, searcher);
    }

    public override string Description()
    {
        return Convert.ToString(a, CultureInfo.InvariantCulture) + "/(" + m.ToString(CultureInfo.InvariantCulture) + "*float(" + source.Description() + ")" + "+" + b.ToString(CultureInfo.InvariantCulture) + ')';
    }

    public override int GetHashCode()
    {
        int h = FloatUtils.FloatToIntBits(a) + FloatUtils.FloatToIntBits(m);
        h ^= (h << 13) | (h >>> 20);
        return h + (FloatUtils.FloatToIntBits(b)) + source.GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (typeof(ReciprocalFloatFunction) != o.GetType())
            return false;
        ReciprocalFloatFunction other = (ReciprocalFloatFunction)(o);
        return this.m == other.m && this.a == other.a && this.b == other.b && this.source.Equals(other.source);
    }
}