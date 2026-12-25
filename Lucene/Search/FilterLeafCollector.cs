namespace Lucene.Search;

/// <summary>
/// <para>
/// <see cref="ILeafCollector"/> delegator.
/// </para>
/// <para>
/// This collector inherits the default batch collection behavior from <see cref="ILeafCollector"/>,
/// which decomposes batches through <c>Collect(int)</c>. This preserves per-document behavior for
/// subclasses that override <c>Collect(int)</c>. Subclasses that only delegate and want to
/// preserve bulk-collection optimizations may override <c>Collect(DocIdStream)</c> and <c>CollectRange(int, int)</c> to forward directly to the wrapped collector.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FilterLeafCollector : ILeafCollector
{
    protected readonly ILeafCollector @in;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public FilterLeafCollector(ILeafCollector @in)
    {
        this.@in = @in;
    }

    public virtual void SetScorer(Scorable scorer)
    {
        @in.SetScorer(scorer);
    }

    public virtual void Collect(int doc)
    {
        @in.Collect(doc);
    }

    public virtual void Finish()
    {
        @in.Finish();
    }

    public override string ToString()
    {
        string name = GetType().GetSimpleName();
        if (name.Length == 0)
        {
            // an anonymous subclass will have empty name?
            name = "FilterLeafCollector";
        }

        return name + "(" + @in + ")";
    }
}
