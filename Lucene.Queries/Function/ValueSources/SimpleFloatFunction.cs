using Lucene.Index;
using Lucene.Queries.Function.DocValues;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// A simple float function with a single argument
/// </summary>
public abstract class SimpleFloatFunction : SingleFunction
{
    public SimpleFloatFunction(ValueSource source) : base(source)
    {
    }

    protected abstract float Func(int doc, FunctionValues vals);
    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        FunctionValues vals = source.GetValues(context, readerContext);
        return new AnonymousFloatDocValues(this, this, vals);
    }

    private sealed class AnonymousFloatDocValues : FloatDocValues
    {
        public override float FloatVal(int doc)
        {
            return this.pclass.Func(doc, vals);
        }

        public override string ToString(int doc)
        {
            return this.pclass.Name() + '(' + vals.ToString(doc) + ')';
        }

        private readonly SimpleFloatFunction pclass;
        private readonly FunctionValues vals;
        public AnonymousFloatDocValues(ValueSource vs, SimpleFloatFunction pclass, FunctionValues vals) : base(vs)
        {
            this.pclass = pclass;
            this.vals = vals;
        }
    }
}
