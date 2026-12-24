using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// Returns the value of <c>IndexReader.MaxDoc()</c> for every document. This is the number of
/// documents including deletions.
/// </summary>
public class MaxDocValueSource : ValueSource
{
    public virtual string Name()
    {
        return "maxdoc";
    }

    public override string Description()
    {
        return Name() + "()";
    }

    public override void CreateWeight(IDictionary<object, object> context, IndexSearcher searcher)
    {
        context.Put("searcher", searcher);
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        IndexSearcher searcher = (IndexSearcher)context["searcher"];
        return new DocFreqValueSource.ConstIntDocValues(searcher.GetIndexReader().MaxDoc(), this);
    }

    public override bool Equals(object o)
    {
        return this.GetType() == o.GetType();
    }

    public override int GetHashCode()
    {
        return this.GetType().GetHashCode();
    }
}
