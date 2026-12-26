using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;

namespace Lucene.Search.Grouping;

/// <summary>
/// A GroupSelector implementation that groups via SortedDocValues
/// </summary>
public class TermGroupSelector : GroupSelector<BytesRef>
{
    private readonly string field;
    private readonly BytesRefHash values = new BytesRefHash();
    private readonly IntIntHashMap ordsToGroupIds = new IntIntHashMap();

    // Java asks the map for every document. Where a field has few values, an array answers sooner: a group for each ordinal, or -1
    private const int MaxOrdsInArray = 16384;
    private int[] groupIdOfOrd = [];
    private bool ordsInArray;
    private readonly bool numbersGroups;

    private SortedDocValues docValues;
    private int groupId;

    private bool secondPass;
    private bool includeEmpty;

    /// <summary>
    /// Create a new TermGroupSelector
    /// </summary>
    /// <param name="field">the SortedDocValues field to use for grouping</param>
    public TermGroupSelector(string field)
    {
        this.field = field;
        this.numbersGroups = GetType() == typeof(TermGroupSelector); // others may change the value
    }

    public override void SetNextReader(LeafReaderContext readerContext)
    {
        this.docValues = DocValues.GetSorted(readerContext.Reader, field);
        int valueCount = docValues.ValueCount;
        ordsInArray = valueCount <= MaxOrdsInArray;
        if (ordsInArray)
        {
            groupIdOfOrd = ArrayUtil.GrowNoCopy(groupIdOfOrd, valueCount);
            groupIdOfOrd.AsSpan(0, valueCount).Fill(-1);
        }
        else
        {
            this.ordsToGroupIds.Clear();
        }

        BytesRef scratch = new BytesRef();
        for (int i = 0; i < values.Count; i++)
        {
            values.Get(i, scratch);
            int ord = this.docValues.LookupTerm(scratch);
            if (ord >= 0)
            {
                SetGroupId(ord, i);
            }
        }
    }

    private void SetGroupId(int ord, int groupId)
    {
        if (ordsInArray)
        {
            groupIdOfOrd[ord] = groupId;
        }
        else
        {
            ordsToGroupIds.Put(ord, groupId);
        }
    }

    public override void SetScorer(Scorable scorer)
    {
    }

    public override State AdvanceTo(int doc)
    {
        if (this.docValues.AdvanceExact(doc) == false)
        {
            groupId = -1;
            return includeEmpty ? State.Accept : State.Skip;
        }

        int ord = docValues.OrdValue;
        int known = ordsInArray ? groupIdOfOrd[ord] : ordsToGroupIds.GetOrDefault(ord, -1);
        if (known >= 0)
        {
            groupId = known;
            return State.Accept;
        }

        if (secondPass)
        {
            return State.Skip;
        }

        groupId = values.Add(docValues.LookupOrd(docValues.OrdValue));
        SetGroupId(ord, groupId);
        return State.Accept;
    }

    internal override int CurrentNumber => numbersGroups ? groupId : -1;

    private BytesRef scratch = new BytesRef();

    public override BytesRef CurrentValue()
    {
        if (groupId == -1)
        {
            return null;
        }

        values.Get(groupId, scratch);
        return scratch;
    }

    public override BytesRef CopyValue()
    {
        if (groupId == -1)
        {
            return null;
        }

        return BytesRef.DeepCopyOf(CurrentValue());
    }

    public override void SetGroups(ICollection<SearchGroup<BytesRef>> searchGroups)
    {
        this.values.Clear();
        this.values.Reinit();
        foreach (SearchGroup<BytesRef> sg in searchGroups)
        {
            if (sg.GroupValue == null)
            {
                includeEmpty = true;
            }
            else
            {
                this.values.Add(sg.GroupValue);
            }
        }

        this.secondPass = true;
    }
}
