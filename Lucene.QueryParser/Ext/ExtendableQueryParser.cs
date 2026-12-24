using Lucene.Analysis;
using Lucene.QueryParsers.Classic;
using Lucene.Search;
using static Lucene.QueryParsers.Ext.Extensions;

namespace Lucene.QueryParsers.Ext;

public class ExtendableQueryParser : QueryParser
{
    private readonly string defaultField;
    private readonly Extensions extensions;
    /// <summary>
    /// Default empty extensions instance
    /// </summary>
    private static readonly Extensions DEFAULT_EXTENSION = new Extensions();
    /// <summary>
    /// Creates a new {@link ExtendableQueryParser} instance
    /// </summary>
    /// <param name = "f">the default query field</param>
    /// <param name = "a">the analyzer used to find terms in a query string</param>
    public ExtendableQueryParser(string f, Analyzer a) : this(f, a, DEFAULT_EXTENSION)
    {
    }

    /// <summary>
    /// Creates a new {@link ExtendableQueryParser} instance
    /// </summary>
    /// <param name = "f">the default query field</param>
    /// <param name = "a">the analyzer used to find terms in a query string</param>
    /// <param name = "ext">the query parser extensions</param>
    public ExtendableQueryParser(string f, Analyzer a, Extensions ext) : base(f, a)
    {
        this.defaultField = f;
        this.extensions = ext;
    }

    /// <summary>
    /// Returns the extension field delimiter character.
    /// </summary>
    /// <returns>the extension field delimiter character.</returns>
    public virtual char GetExtensionFieldDelimiter()
    {
        return extensions.GetExtensionFieldDelimiter();
    }

    protected override Query GetFieldQuery(string field, string queryText, bool quoted)
    {
        Pair<string, string> splitExtensionField = this.extensions.SplitExtensionField(defaultField, field);
        ParserExtension extension = this.extensions.GetExtension(splitExtensionField.cud);
        if (extension != null)
        {
            return extension.Parse(new ExtensionQuery(this, splitExtensionField.cur, queryText));
        }

        return base.GetFieldQuery(field, queryText, quoted);
    }
}
