using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Function.ValueSources;
using Lucene.Util;
using Lucene.Util.Mutable;

namespace Lucene.Search.Grouping;

public class TestValueSourceGroupSelector : BaseGroupSelectorTestCase<MutableValue>
{
    protected override void AddGroupField(Document document, int id)
    {
        string groupValue = "group" + Random().NextInt(10);
        document.Add(new SortedDocValuesField("groupField", new BytesRef(groupValue)));
        document.Add(new TextField("groupField", groupValue, Field.Store.No));
    }

    protected override GroupSelector<MutableValue> GroupSelector => new ValueSourceGroupSelector(new SortedSetFieldSource("groupField"), new Dictionary<object, object>());

    protected override Query FilterQuery(MutableValue groupValue)
    {
        return new TermQuery(new Term("groupField", groupValue.ToObject().ToString()));
    }
}
