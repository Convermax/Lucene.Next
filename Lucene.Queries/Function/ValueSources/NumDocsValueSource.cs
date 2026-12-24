using Lucene.Index;

namespace Lucene.Queries.Function.ValueSources;

public class NumDocsValueSource : ValueSource
{
    public virtual string Name()
    {
        return "numdocs";
    }

    public override string Description()
    {
        return Name() + "()";
    }

    public override FunctionValues GetValues(IDictionary<object, object> context, LeafReaderContext readerContext)
    {
        // Searcher has no numdocs so we must use the reader instead
        return new DocFreqValueSource.ConstIntDocValues(ReaderUtil.GetTopLevelContext(readerContext).Reader().NumDocs(), this);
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
