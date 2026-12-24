namespace Lucene.Search;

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
