using System.Text;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Abstract parent class for <see cref="Lucene.Queries.Function.ValueSource"/> implementations that wrap multiple ValueSources and
/// apply their own logic.
/// </summary>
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
    /// Helper utility for <see cref="Lucene.Queries.Function.FunctionValues"/>
    /// </summary>
    /// <returns>true if <i>all</i> of the specified <c>values</c> <see cref="Lucene.Queries.Function.FunctionValues.Exists"/>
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
    /// Helper utility for <see cref="Lucene.Queries.Function.FunctionValues"/>
    /// </summary>
    /// <returns>true if <i>any</i> of the specified <c>values</c> <see cref="Lucene.Queries.Function.FunctionValues.Exists"/>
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
    /// Equivalent to the <c>FunctionValues[]</c> method with the same name, but optimized for dealing
    /// with exactly 2 arguments.
    /// </summary>
    /// <returns>true if <i>both</i> of the specified <c>values</c> <see cref="Lucene.Queries.Function.FunctionValues.Exists"/> for the specified doc, else false.</returns>
    /// <seealso cref="AnyExists(int, FunctionValues[])"/>
    public static bool AllExists(int doc, FunctionValues values1, FunctionValues values2)
    {
        return values1.Exists(doc) && values2.Exists(doc);
    }

    /// <summary>
    /// Equivalent to the <c>FunctionValues[]</c> method with the same name, but optimized for dealing
    /// with exactly 2 arguments.
    /// </summary>
    /// <returns>true if <i>either</i> of the specified <c>values</c> <see cref="Lucene.Queries.Function.FunctionValues.Exists"/> for the specified doc, else false.</returns>
    /// <seealso cref="AnyExists(int, FunctionValues[])"/>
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
        MultiFunction other = (MultiFunction)o;
        return Objects.Equals(this.sources, other.sources);
    }
}
