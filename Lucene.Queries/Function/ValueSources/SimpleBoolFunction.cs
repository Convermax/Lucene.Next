using Lucene.Index;
using Lucene.Queries.Function.DocValues;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

public abstract class SimpleBoolFunction : BoolFunction
{
    protected readonly ValueSource source;
    public SimpleBoolFunction(ValueSource source)
    {
        this.source = source;
    }

    protected abstract string Name();
    protected abstract bool Func(int doc, FunctionValues vals);
    public override BoolDocValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        FunctionValues vals = source.GetValues(context, readerContext);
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
            return this.pclass.Name() + '(' + vals.ToString(doc) + ')';
        }

        private readonly Lucene.Queries.Function.ValueSource vs;
        private readonly SimpleBoolFunction pclass;
        private readonly FunctionValues vals;
        public AnonymousBoolDocValues(Lucene.Queries.Function.ValueSource vs, SimpleBoolFunction pclass, FunctionValues vals) : base(vs)
        {
            this.pclass = pclass;
            this.vals = vals;
        }
    }

    public override string Description()
    {
        return Name() + '(' + source.Description() + ')';
    }

    public override int GetHashCode()
    {
        return source.GetHashCode() + Name().GetHashCode();
    }

    public override bool Equals(object o)
    {
        if (this.GetType() != o.GetType())
            return false;
        SimpleBoolFunction other = (SimpleBoolFunction)(o);
        return this.source.Equals(other.source);
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        source.CreateWeight(context, searcher);
    }
}
