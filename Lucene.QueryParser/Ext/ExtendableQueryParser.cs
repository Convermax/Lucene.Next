using Lucene.Analysis;
using Lucene.QueryParsers.Classic;
using Lucene.Search;
using static Lucene.QueryParsers.Ext.Extensions;

namespace Lucene.QueryParsers.Ext;

/// <summary>
/// <para>
/// The <see cref="ExtendableQueryParser"/> enables arbitrary query parser extension based on a
/// customizable field naming scheme. The lucene query syntax allows implicit and explicit field
/// definitions as query prefix followed by a colon (':') character. The <see cref="ExtendableQueryParser"/> allows to encode extension keys into the field symbol associated with a
/// registered instance of <see cref="ParserExtension"/>. A customizable separation character separates the
/// extension key from the actual field symbol. The <see cref="ExtendableQueryParser"/> splits (see <see cref="Extensions.SplitExtensionField(string, string)"/>) the extension key from the field symbol and
/// tries to resolve the associated <see cref="ParserExtension"/>. If the parser can't resolve the key or
/// the field token does not contain a separation character, <see cref="ExtendableQueryParser"/> yields the
/// same behavior as its super class <see cref="QueryParser"/>. Otherwise, if the key is associated with a
/// <see cref="ParserExtension"/> instance, the parser builds an instance of <see cref="ExtensionQuery"/> to be
/// processed by <see cref="ParserExtension.Parse(ExtensionQuery)"/>.If a extension field does not contain
/// a field part the default field for the query will be used.
/// </para>
/// <para>
/// To guarantee that an extension field is processed with its associated extension, the extension
/// query part must escape any special characters like '*' or '['. If the extension query contains
/// any whitespace characters, the extension query part must be enclosed in quotes. Example ('_' used
/// as separation character):
/// </para>
/// <code>
///   title_customExt:"Apache Lucene\?" OR content_customExt:prefix\*
/// </code>
/// <para>
/// Search on the default field:
/// </para>
/// <code>
///   _customExt:"Apache Lucene\?" OR _customExt:prefix\*
/// </code>
/// <para>
/// The <see cref="ExtendableQueryParser"/> itself does not implement the logic how field and extension
/// key are separated or ordered. All logic regarding the extension key and field symbol parsing is
/// located in <see cref="Extensions"/>. Customized extension schemes should be implemented by sub-classing
/// <see cref="Extensions"/>.
/// </para>
/// <para>
/// For details about the default encoding scheme see <see cref="Extensions"/>.
/// </para>
/// </summary>
/// <seealso cref="Extensions"/>
/// <seealso cref="ParserExtension"/>
/// <seealso cref="ExtensionQuery"/>
public class ExtendableQueryParser : QueryParser
{
    private readonly string defaultField;
    private readonly Extensions extensions;
    /// <summary>
    /// Default empty extensions instance
    /// </summary>
    private static readonly Extensions DEFAULT_EXTENSION = new Extensions();
    /// <summary>
    /// Creates a new <see cref="Lucene.QueryParsers.Ext.ExtendableQueryParser"/> instance
    /// </summary>
    /// <param name="f">the default query field</param>
    /// <param name="a">the analyzer used to find terms in a query string</param>
    public ExtendableQueryParser(string f, Analyzer a) : this(f, a, DEFAULT_EXTENSION)
    {
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.QueryParsers.Ext.ExtendableQueryParser"/> instance
    /// </summary>
    /// <param name="f">the default query field</param>
    /// <param name="a">the analyzer used to find terms in a query string</param>
    /// <param name="ext">the query parser extensions</param>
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
