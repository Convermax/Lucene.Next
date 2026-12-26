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
    }

    public override void SetNextReader(LeafReaderContext readerContext)
    {
        this.docValues = DocValues.GetSorted(readerContext.Reader, field);
        this.ordsToGroupIds.Clear();
        BytesRef scratch = new BytesRef();
        for (int i = 0; i < values.Count; i++)
        {
            values.Get(i, scratch);
            int ord = this.docValues.LookupTerm(scratch);
            if (ord >= 0)
            {
                ordsToGroupIds.Put(ord, i);
            }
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
        if (ordsToGroupIds.ContainsKey(ord))
        {
            groupId = ordsToGroupIds.Get(ord);
            return State.Accept;
        }

        if (secondPass)
        {
            return State.Skip;
        }

        groupId = values.Add(docValues.LookupOrd(docValues.OrdValue));
        ordsToGroupIds.Put(ord, groupId);
        return State.Accept;
    }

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
