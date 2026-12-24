namespace Lucene.Search;

/// <summary>
/// <para>
/// Filter a <see cref="Scorable"/>, intercepting methods and optionally changing their return values
/// </para>
/// <para>
/// The default implementation simply passes all calls to its delegate, with the exception of
/// <c>SetMinCompetitiveScore(float)</c> which defaults to a no-op.
/// </para>
/// </summary>
public class FilterScorable : Scorable
{
    internal readonly Scorable @in;
    /// <summary>
    /// Filter a scorer
    /// </summary>
    /// <param name = "in">the scorer to filter</param>
    public FilterScorable(Scorable @in)
    {
        this.@in = @in;
    }

    public override float Score()
    {
        return @in.Score();
    }

    public override ICollection<ChildScorable> GetChildren()
    {
        return Collections.SingletonList(new ChildScorable(@in, "FILTER"));
    }
}
