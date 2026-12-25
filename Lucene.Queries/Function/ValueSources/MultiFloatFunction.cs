using System.Text;
using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Abstract <see cref="Lucene.Queries.Function.ValueSource"/> implementation which wraps multiple ValueSources and applies an
/// extendable float function to their values.
/// </summary>
public abstract class MultiFloatFunction : ValueSource
{
    protected readonly ValueSource[] sources;
    public MultiFloatFunction(ValueSource[] sources)
    {
        this.sources = sources;
    }

    protected abstract string Name { get; }
    protected abstract float Func(int doc, FunctionValues[] valsArr);
    /// <summary>
    /// <para>
    /// Called by <see cref="Lucene.Queries.Function.FunctionValues.Exists"/> for each document.
    /// </para>
    /// <para>
    /// Default impl returns true if <i>all</i> of the specified <c>values</c> <see cref="Lucene.Queries.Function.FunctionValues.Exists"/> for the specified doc, else false.
    /// </para>
    /// </summary>
    /// <seealso cref="Lucene.Queries.Function.FunctionValues.Exists"/>
    /// <seealso cref="MultiFunction.AllExists(int, FunctionValues[])"/>
    protected virtual bool Exists(int doc, FunctionValues[] valsArr)
    {
        return MultiFunction.AllExists(doc, valsArr);
    }

    public override string Description
    {
        get
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(Name).Append('(');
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
            return MultiFunction.ToString(this.pclass.Name, valsArr, doc);
        }

        private readonly MultiFloatFunction pclass;
        private readonly FunctionValues[] valsArr;
        public AnonymousFloatDocValues(ValueSource vs, MultiFloatFunction pclass, FunctionValues[] valsArr) : base(vs)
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
        return Arrays.GetHashCode(sources) + Name.GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        MultiFloatFunction other = (MultiFloatFunction)o;
        return this.Name.Equals(other.Name) && Arrays.Equals(this.sources, other.sources);
    }
}
