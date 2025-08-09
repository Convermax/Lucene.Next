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
public abstract class MultiFloatFunction : ValueSource
{
    protected readonly ValueSource[] sources;
    public MultiFloatFunction(ValueSource[] sources)
    {
        this.sources = sources;
    }

    protected abstract string Name();
    protected abstract float Func(int doc, FunctionValues[] valsArr);
    /// <summary>
    /// Called by {@link FunctionValues#exists} for each document.
    /// 
    /// <p>Default impl returns true if <em>all</em> of the specified <code>values</code> {@link
    /// FunctionValues#exists} for the specified doc, else false.
    /// </summary>
    /// <remarks>
    /// @seeFunctionValues#exists
    /// @seeMultiFunction#allExists
    /// </remarks>
    protected virtual bool Exists(int doc, FunctionValues[] valsArr)
    {
        return MultiFunction.AllExists(doc, valsArr);
    }

    public override string Description()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(Name()).Append('(');
        bool firstTime = true;
        foreach (ValueSource source in sources)
        {
            if (firstTime)
            {
                firstTime = false;
            }
            else
            {
                sb.Append(',');
            }

            sb.Append(source);
        }

        sb.Append(')');
        return sb.ToString();
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        FunctionValues[] valsArr = new FunctionValues[sources.Length];
        for (int i = 0; i < sources.Length; i++)
        {
            valsArr[i] = sources[i].GetValues(context, readerContext);
        }

        return new AnonymousFloatDocValues(this, this, valsArr);
    }

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        public override float FloatVal(int doc)
        {
            return this.pclass.Func(doc, valsArr);
        }

        public override bool Exists(int doc)
        {
            return this.pclass.Exists(doc, valsArr);
        }

        public override string ToString(int doc)
        {
            return MultiFunction.ToString(this.pclass.Name(), valsArr, doc);
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly MultiFloatFunction pclass;
        private readonly FunctionValues[] valsArr;
        public AnonymousFloatDocValues(Lucene.Queries.Function.ValueSource vs, MultiFloatFunction pclass, FunctionValues[] valsArr) : base(vs)
        {
            this.pclass = pclass;
            this.valsArr = valsArr;
        }
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        foreach (ValueSource source in sources)
        {
            source.CreateWeight(context, searcher);
        }
    }

    public override int GetHashCode()
    {
        return DummyArrays.GetHashCode(sources) + Name().GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        MultiFloatFunction other = (MultiFloatFunction)(o);
        return this.Name().Equals(other.Name()) && DummyArrays.Equals(this.sources, other.sources);
    }
}