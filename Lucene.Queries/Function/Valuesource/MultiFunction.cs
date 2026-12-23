using Lucene.Index;
using Lucene.Queries.Function;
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
public abstract class MultiFunction : ValueSource
{
    protected readonly IList<ValueSource> sources;
    public MultiFunction(IList<ValueSource> sources)
    {
        this.sources = sources;
    }

    protected abstract string Name();
    public override string Description()
    {
        return Description(Name(), sources);
    }

    /// <summary>
    /// Helper utility for {@link FunctionValues}
    /// </summary>
    /// <returns>true if <em>all</em> of the specified <code>values</code> {@link FunctionValues#exists}
    ///     for the specified doc, else false.</returns>
    public static bool AllExists(int doc, FunctionValues[] values)
    {
        foreach (FunctionValues v in values)
        {
            if (!v.Exists(doc))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Helper utility for {@link FunctionValues}
    /// </summary>
    /// <returns>true if <em>any</em> of the specified <code>values</code> {@link FunctionValues#exists}
    ///     for the specified doc, else false.</returns>
    public static bool AnyExists(int doc, FunctionValues[] values)
    {
        foreach (FunctionValues v in values)
        {
            if (v.Exists(doc))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Equivalent to the {@code FunctionValues[]} method with the same name, but optimized for dealing
    /// with exactly 2 arguments.
    /// </summary>
    /// <returns>true if <em>both</em> of the specified <code>values</code> {@link
    ///     FunctionValues#exists} for the specified doc, else false.</returns>
    /// <remarks>@see#anyExists(int,FunctionValues[])</remarks>
    public static bool AllExists(int doc, FunctionValues values1, FunctionValues values2)
    {
        return values1.Exists(doc) && values2.Exists(doc);
    }

    /// <summary>
    /// Equivalent to the {@code FunctionValues[]} method with the same name, but optimized for dealing
    /// with exactly 2 arguments.
    /// </summary>
    /// <returns>true if <em>either</em> of the specified <code>values</code> {@link
    ///     FunctionValues#exists} for the specified doc, else false.</returns>
    /// <remarks>@see#anyExists(int,FunctionValues[])</remarks>
    public static bool AnyExists(int doc, FunctionValues values1, FunctionValues values2)
    {
        return values1.Exists(doc) || values2.Exists(doc);
    }

    public static string Description(string name, IList<ValueSource> sources)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(name).Append('(');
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

    public static FunctionValues[] ValsArr(IList<ValueSource> sources, IDictionary<object, object> fcontext, LeafReaderContext readerContext)
    {
        FunctionValues[] valsArr = new FunctionValues[sources.Count];
        int i = 0;
        foreach (ValueSource source in sources)
        {
            valsArr[i++] = source.GetValues(fcontext, readerContext);
        }

        return valsArr;
    }

    /// <summary>
    /// Base implementation that wraps multiple sources
    /// </summary>
    public class Values : FunctionValues
    {
        internal readonly FunctionValues[] valsArr;
        public Values(FunctionValues[] valsArr, MultiFunction pclass)
        {
            this.pclass = pclass;
            this.valsArr = valsArr;
        }

        public override string ToString(int doc)
        {
            return MultiFunction.ToString(this.pclass.Name(), valsArr, doc);
        }

        public override ValueFiller GetValueFiller()
        {
            // TODO: need ValueSource.type() to determine correct type
            return base.GetValueFiller();
        }

        private readonly MultiFunction pclass;
    }

    public static string ToString(string name, FunctionValues[] valsArr, int doc)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(name).Append('(');
        bool firstTime = true;
        foreach (FunctionValues vals in valsArr)
        {
            if (firstTime)
            {
                firstTime = false;
            }
            else
            {
                sb.Append(',');
            }

            sb.Append(vals.ToString(doc));
        }

        sb.Append(')');
        return sb.ToString();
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
        return Objects.Hash(sources) + Name().GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        MultiFunction other = (MultiFunction)(o);
        return Objects.Equals(this.sources, other.sources);
    }
}