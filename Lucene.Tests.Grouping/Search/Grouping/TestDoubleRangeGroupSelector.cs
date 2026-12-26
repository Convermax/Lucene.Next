using Lucene.Documents;

namespace Lucene.Search.Grouping;

public class TestDoubleRangeGroupSelector : BaseGroupSelectorTestCase<DoubleRange>
{
    protected override void AddGroupField(Document document, int id)
    {
        if (Rarely())
        {
            return; // missing value
        }
        // numbers between 0 and 1000, groups are 100 wide from 100 to 900
        double value = Random().NextDouble() * 1000;
        document.Add(new DoublePoint("double", value));
        document.Add(new NumericDocValuesField("double", BitConverter.DoubleToInt64Bits(value)));
    }

    protected override GroupSelector<DoubleRange> GroupSelector => new DoubleRangeGroupSelector(DoubleValuesSource.FromDoubleField("double"), new DoubleRangeFactory(100, 100, 900));

    protected override Query FilterQuery(DoubleRange groupValue)
    {
        if (groupValue == null)
        {
            return new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Filter).Add(new FieldExistsQuery("double"), Occur.MustNot).Build();
        }

        return DoublePoint.NewRangeQuery("double", groupValue.Min, MathUtils.NextDown(groupValue.Max));
    }
}
