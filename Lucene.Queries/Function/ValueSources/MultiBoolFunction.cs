using System.Text;
using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Abstract <see cref="Lucene.Queries.Function.ValueSource"/> implementation which wraps multiple ValueSources and applies an
/// extendable boolean function to their values.
/// </summary>
public abstract class MultiBoolFunction : BoolFunction
{
    protected readonly IList<ValueSource> sources;
    public MultiBoolFunction(IList<ValueSource> sources)
    {
        this.sources = sources;
    }

    protected abstract string Name { get; }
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
            StringBuilder sb = new StringBuilder(this.pclass.Name);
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

        private readonly MultiBoolFunction pclass;
        private readonly FunctionValues[] vals;
        public AnonymousBoolDocValues(ValueSource vs, MultiBoolFunction pclass, FunctionValues[] vals) : base(vs)
        {
            this.pclass = pclass;
            this.vals = vals;
        }
    }

    public override string Description
    {
        get
        {
            StringBuilder sb = new StringBuilder(Name);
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

                sb.Append(source.Description);
            }

            sb.Append(')');
            return sb.ToString();
        }
    }

    public override int GetHashCode()
    {
        return Objects.Hash(sources) + Name.GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        MultiBoolFunction other = (MultiBoolFunction)o;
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
