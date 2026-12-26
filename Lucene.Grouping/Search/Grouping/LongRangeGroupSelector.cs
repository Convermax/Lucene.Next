using Lucene.Index;

namespace Lucene.Search.Grouping;

/// <summary>
/// A GroupSelector implementation that groups documents by long values
/// </summary>
public class LongRangeGroupSelector : GroupSelector<LongRange>
{
    private readonly LongValuesSource source;
    private readonly LongRangeFactory rangeFactory;

    private HashSet<LongRange> inSecondPass;
    private bool includeEmpty;
    private bool positioned;
    private LongRange current;

    private LeafReaderContext context;
    private LongValues values;

    /// <summary>
    /// Creates a new LongRangeGroupSelector
    /// </summary>
    /// <param name="source">a LongValuesSource to retrieve long values per document</param>
    /// <param name="rangeFactory">a LongRangeFactory that defines how to group the long values into range
    ///     buckets</param>
    public LongRangeGroupSelector(LongValuesSource source, LongRangeFactory rangeFactory)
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

        this.current = rangeFactory.GetRange(values.LongValue(), this.current);
        if (inSecondPass == null)
        {
            return State.Accept;
        }

        return inSecondPass.Contains(this.current) ? State.Accept : State.Skip;
    }

    public override LongRange CurrentValue()
    {
        return positioned ? this.current : null;
    }

    public override LongRange CopyValue()
    {
        return positioned ? new LongRange(this.current.Min, this.current.Max) : null;
    }

    public override void SetGroups(ICollection<SearchGroup<LongRange>> searchGroups)
    {
        inSecondPass = new HashSet<LongRange>();
        foreach (SearchGroup<LongRange> group in searchGroups)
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
