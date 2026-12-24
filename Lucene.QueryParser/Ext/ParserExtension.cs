using J2N.Text;
using Lucene.Queryparser.Classic;
using Lucene.Search;

namespace Lucene.Queryparser.Ext;

public abstract class ParserExtension
{
    /// <summary>
    /// Processes the given {@link ExtensionQuery} and returns a corresponding {@link Query} instance.
    /// Subclasses must either return a {@link Query} instance or raise a {@link ParseException}. This
    /// method must not return <code>null</code>.
    /// </summary>
    /// <param name = "query">the extension query</param>
    /// <returns>a new query instance</returns>
    /// <exception cref = "ParseException">if the query can not be parsed.</exception>
    public abstract Query Parse(ExtensionQuery query);
}
