using Lucene.Index;

namespace Lucene.Search.Grouping;

/// <summary>
/// A GroupSelector implementation that groups documents by double values
/// </summary>
public class DoubleRangeGroupSelector : GroupSelector<DoubleRange>
{
    private readonly DoubleValuesSource source;
    private readonly DoubleRangeFactory rangeFactory;

    private HashSet<DoubleRange> inSecondPass;
    private bool includeEmpty;
    private bool positioned;
    private DoubleRange current;

    private LeafReaderContext context;
    private DoubleValues values;

    /// <summary>
    /// Creates a new DoubleRangeGroupSelector
    /// </summary>
    /// <param name="source">a DoubleValuesSource to retrieve double values per document</param>
    /// <param name="rangeFactory">a DoubleRangeFactory that defines how to group the double values into range
    ///     buckets</param>
    public DoubleRangeGroupSelector(DoubleValuesSource source, DoubleRangeFactory rangeFactory)
    {
        this.source = source;
        this.rangeFactory = rangeFactory;
    }

    public override void SetNextReader(LeafReaderContext readerContext)
    {
        this.context = readerContext;
    }

    public override void SetScorer(Scorable scorer)
    {
        this.values = source.GetValues(context, DoubleValuesSource.FromScorer(scorer));
    }

    public override State AdvanceTo(int doc)
    {
        positioned = values.AdvanceExact(doc);
        if (positioned == false)
        {
            return includeEmpty ? State.Accept : State.Skip;
        }

        this.current = rangeFactory.GetRange(values.DoubleValue(), this.current);
        if (inSecondPass == null)
        {
            return State.Accept;
        }

        return inSecondPass.Contains(this.current) ? State.Accept : State.Skip;
    }

    public override DoubleRange CurrentValue()
    {
        return positioned ? this.current : null;
    }

    public override DoubleRange CopyValue()
    {
        return positioned ? new DoubleRange(this.current.Min, this.current.Max) : null;
    }

    public override void SetGroups(ICollection<SearchGroup<DoubleRange>> searchGroups)
    {
        inSecondPass = new HashSet<DoubleRange>();
        foreach (SearchGroup<DoubleRange> group in searchGroups)
        {
            if (group.GroupValue == null)
            {
                includeEmpty = true;
            }
            else
            {
                inSecondPass.Add(group.GroupValue);
            }
        }
    }
}
