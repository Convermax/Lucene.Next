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

namespace Lucene.Queries.Function.Valuesource;
public abstract class DualFloatFunction : ValueSource
{
    protected readonly ValueSource a;
    protected readonly ValueSource b;
    /// <summary>
    /// </summary>
    /// <param name = "a">the base.</param>
    /// <param name = "b">the exponent.</param>
    public DualFloatFunction(ValueSource a, ValueSource b)
    {
        this.a = a;
        this.b = b;
    }

    protected abstract string Name();
    protected abstract float Func(int doc, FunctionValues aVals, FunctionValues bVals);
    public override string Description()
    {
        return Name() + "(" + a.Description() + "," + b.Description() + ")";
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        FunctionValues aVals = a.GetValues(context, readerContext);
        FunctionValues bVals = b.GetValues(context, readerContext);
        return new AnonymousFloatDocValues(this, this, aVals, bVals);
    }

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        public override float FloatVal(int doc)
        {
            return this.pclass.Func(doc, aVals, bVals);
        }

        /// <summary>
        /// True if and only if <em>all</em> of the wrapped {@link FunctionValues} <code>exists</code>
        /// for the specified doc
        /// </summary>
        public override bool Exists(int doc)
        {
            return MultiFunction.AllExists(doc, aVals, bVals);
        }

        public override string ToString(int doc)
        {
            return this.pclass.Name() + '(' + aVals.ToString(doc) + ',' + bVals.ToString(doc) + ')';
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly DualFloatFunction pclass;
        private readonly FunctionValues aVals;
        private readonly FunctionValues bVals;
        public AnonymousFloatDocValues(Lucene.Queries.Function.ValueSource vs, DualFloatFunction pclass, FunctionValues aVals, FunctionValues bVals) : base(vs)
        {
            this.pclass = pclass;
            this.aVals = aVals;
            this.bVals = bVals;
        }
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        a.CreateWeight(context, searcher);
        b.CreateWeight(context, searcher);
    }

    public override int GetHashCode()
    {
        int h = a.GetHashCode();
        h ^= (h << 13) | (h >>> 20);
        h += b.GetHashCode();
        h ^= (h << 23) | (h >>> 10);
        h += Name().GetHashCode();
        return h;
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        DualFloatFunction other = (DualFloatFunction)(o);
        return this.a.Equals(other.a) && this.b.Equals(other.b);
    }
}