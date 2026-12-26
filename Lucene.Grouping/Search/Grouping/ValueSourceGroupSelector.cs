using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Util.Mutable;

namespace Lucene.Search.Grouping;

/// <summary>
/// A GroupSelector that groups via a ValueSource
/// </summary>
public class ValueSourceGroupSelector : GroupSelector<MutableValue>
{
    private readonly ValueSource valueSource;
    private readonly Dictionary<object, object> context;

    private HashSet<MutableValue> secondPassGroups;
    private bool includeEmpty;

    /// <summary>
    /// Create a new ValueSourceGroupSelector
    /// </summary>
    /// <param name="valueSource">the ValueSource to group by</param>
    /// <param name="context">a context map for the ValueSource</param>
    public ValueSourceGroupSelector(ValueSource valueSource, Dictionary<object, object> context)
    {
        this.valueSource = valueSource;
        this.context = context;
    }

    private FunctionValues.ValueFiller filler;

    public override void SetNextReader(LeafReaderContext readerContext)
    {
        FunctionValues values = valueSource.GetValues(context, readerContext);
        this.filler = values.GetValueFiller();
    }

    public override void SetScorer(Scorable scorer)
    {
    }

    public override State AdvanceTo(int doc)
    {
        this.filler.FillValue(doc);
        MutableValue value = filler.Value;
        if (value.Exists == false)
        {
            return includeEmpty ? State.Accept : State.Skip;
        }

        if (secondPassGroups != null)
        {
            if (secondPassGroups.Contains(value) == false)
            {
                return State.Skip;
            }
        }

        return State.Accept;
    }

    public override MutableValue CurrentValue()
    {
        return filler.Value;
    }

    public override MutableValue CopyValue()
    {
        return filler.Value.Duplicate();
    }

    public override void SetGroups(ICollection<SearchGroup<MutableValue>> searchGroups)
    {
        secondPassGroups = new HashSet<MutableValue>();
        foreach (SearchGroup<MutableValue> group in searchGroups)
        {
            if (group.GroupValue.Exists == false)
            {
                includeEmpty = true;
            }
            else
            {
                secondPassGroups.Add(group.GroupValue);
            }
        }
    }
}
