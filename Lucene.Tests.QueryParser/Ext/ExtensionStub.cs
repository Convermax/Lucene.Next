using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queryparser.Ext;

internal class ExtensionStub : ParserExtension
{
    public override Query Parse(ExtensionQuery components)
    {
        return new TermQuery(new Term(components.field, components.rawQueryString));
    }
}
