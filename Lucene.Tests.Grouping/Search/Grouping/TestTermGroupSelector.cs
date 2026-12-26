using Lucene.Documents;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Grouping;

public class TestTermGroupSelector : BaseGroupSelectorTestCase<BytesRef>
{
    protected override void AddGroupField(Document document, int id)
    {
        if (Rarely())
        {
            return; // missing value
        }

        string groupValue = "group" + Random().NextInt(10);
        document.Add(new SortedDocValuesField("groupField", new BytesRef(groupValue)));
        document.Add(new TextField("groupField", groupValue, Field.Store.No));
    }

    protected override GroupSelector<BytesRef> GroupSelector => new TermGroupSelector("groupField");

    protected override Query FilterQuery(BytesRef groupValue)
    {
        if (groupValue == null)
        {
            return new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Filter).Add(new FieldExistsQuery("groupField"), Occur.MustNot).Build();
        }

        return new TermQuery(new Term("groupField", groupValue));
    }
}
