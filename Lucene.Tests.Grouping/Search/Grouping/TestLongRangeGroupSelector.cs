using Lucene.Documents;

namespace Lucene.Search.Grouping;

public class TestLongRangeGroupSelector : BaseGroupSelectorTestCase<LongRange>
{
    protected override void AddGroupField(Document document, int id)
    {
        if (Rarely())
        {
            return; // missing value
        }
        // numbers between 0 and 1000, groups are 100 wide from 100 to 900
        long value = Random().NextInt(1000);
        document.Add(new LongPoint("long", value));
        document.Add(new NumericDocValuesField("long", value));
    }

    protected override GroupSelector<LongRange> GroupSelector => new LongRangeGroupSelector(LongValuesSource.FromLongField("long"), new LongRangeFactory(100, 100, 900));

    protected override Query FilterQuery(LongRange groupValue)
    {
        if (groupValue == null)
        {
            return new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Filter).Add(new FieldExistsQuery("long"), Occur.MustNot).Build();
        }

        return LongPoint.NewRangeQuery("long", groupValue.Min, groupValue.Max - 1);
    }
}
