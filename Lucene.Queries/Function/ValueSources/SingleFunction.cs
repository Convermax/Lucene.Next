using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// A function with a single argument
/// </summary>
public abstract class SingleFunction : ValueSource
{
    protected readonly ValueSource source;
    public SingleFunction(ValueSource source)
    {
        this.source = source;
    }

    protected abstract string Name();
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
        SingleFunction other = (SingleFunction)o;
        return this.Name().Equals(other.Name()) && this.source.Equals(other.source);
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        source.CreateWeight(context, searcher);
    }
}
