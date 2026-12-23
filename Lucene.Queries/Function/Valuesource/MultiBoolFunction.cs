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
public abstract class MultiBoolFunction : BoolFunction
{
    protected readonly IList<ValueSource> sources;
    public MultiBoolFunction(IList<ValueSource> sources)
    {
        this.sources = sources;
    }

    protected abstract string Name();
    protected abstract bool Func(int doc, FunctionValues[] vals);
    public override BoolDocValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        FunctionValues[] vals = new FunctionValues[sources.Count];
        int i = 0;
        foreach (ValueSource source in sources)
        {
            vals[i++] = source.GetValues(context, readerContext);
        }

        return new AnonymousBoolDocValues(this, this, vals);
    }

    private sealed class AnonymousBoolDocValues : BoolDocValues
    {
        public override bool BoolVal(int doc)
        {
            return this.pclass.Func(doc, vals);
        }

        public override string ToString(int doc)
        {
            StringBuilder sb = new StringBuilder(this.pclass.Name());
            sb.Append('(');
            bool first = true;
            foreach (FunctionValues dv in vals)
            {
                if (first)
                {
                    first = false;
                }
                else
                {
                    sb.Append(',');
                }

                sb.Append(dv.ToString(doc));
            }

            sb.Append(')');
            return sb.ToString();
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly MultiBoolFunction pclass;
        private readonly FunctionValues[] vals;
        public AnonymousBoolDocValues(Lucene.Queries.Function.ValueSource vs, MultiBoolFunction pclass, FunctionValues[] vals) : base(vs)
        {
            this.pclass = pclass;
            this.vals = vals;
        }
    }

    public override string Description()
    {
        StringBuilder sb = new StringBuilder(Name());
        sb.Append('(');
        bool first = true;
        foreach (ValueSource source in sources)
        {
            if (first)
            {
                first = false;
            }
            else
            {
                sb.Append(',');
            }

            sb.Append(source.Description());
        }

        sb.Append(')');
        return sb.ToString();
    }

    public override int GetHashCode()
    {
        return Objects.Hash(sources) + Name().GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        MultiBoolFunction other = (MultiBoolFunction)(o);
        return Objects.Equals(this.sources, other.sources);
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        foreach (ValueSource source in sources)
        {
            source.CreateWeight(context, searcher);
        }
    }
}