using System.Text;
using Lucene.QueryParsers.Classic;

namespace Lucene.QueryParsers.Ext;

/// <summary>
/// <para>
/// The <see cref="Extensions"/> class represents an extension mapping to associate <see cref="ParserExtension"/>
/// instances with extension keys. An extension key is a string encoded into a Lucene standard query
/// parser field symbol recognized by <see cref="ExtendableQueryParser"/>. The query parser passes each
/// extension field token to <c>SplitExtensionField(string, string)</c> to separate the extension
/// key from the field identifier.
/// </para>
/// <para>
/// In addition to the key to extension mapping this class also defines the field name overloading
/// scheme. <see cref="ExtendableQueryParser"/> uses the given extension to split the actual field name and
/// extension key by calling <c>SplitExtensionField(string, string)</c>. To change the order or the
/// key / field name encoding scheme users can subclass <see cref="Extensions"/> to implement their own.
/// </para>
/// </summary>
/// <seealso cref="ExtendableQueryParser"/>
/// <seealso cref="ParserExtension"/>
public class Extensions
{
    private readonly IDictionary<string, ParserExtension> extensions = new Dictionary<string, ParserExtension>();
    private readonly char extensionFieldDelimiter;
    /// <summary>
    /// The default extension field delimiter character. This constant is set to ':'
    /// </summary>
    public static readonly char DEFAULT_EXTENSION_FIELD_DELIMITER = ':';
    /// <summary>
    /// Creates a new <see cref="Lucene.QueryParsers.Ext.Extensions"/> instance with the <see cref="DEFAULT_EXTENSION_FIELD_DELIMITER"/>
    /// as a delimiter character.
    /// </summary>
    public Extensions() : this(DEFAULT_EXTENSION_FIELD_DELIMITER)
    {
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.QueryParsers.Ext.Extensions"/> instance
    /// </summary>
    /// <param name="extensionFieldDelimiter">the extensions field delimiter character</param>
    public Extensions(char extensionFieldDelimiter)
    {
        this.extensionFieldDelimiter = extensionFieldDelimiter;
    }

    /// <summary>
    /// Adds a new <see cref="ParserExtension"/> instance associated with the given key.
    /// </summary>
    /// <param name="key">the parser extension key</param>
    /// <param name="extension">the parser extension</param>
    public virtual void Add(string key, ParserExtension extension)
    {
        this.extensions.Put(key, extension);
    }

    /// <summary>
    /// Returns the <see cref="ParserExtension"/> instance for the given key or <c>null</c> if no
    /// extension can be found for the key.
    /// </summary>
    /// <param name="key">the extension key</param>
    /// <returns>the <see cref="ParserExtension"/> instance for the given key or <c>null</c> if no
    ///     extension can be found for the key.</returns>
    public ParserExtension GetExtension(string key)
    {
        return key == null ? null : this.extensions.GetValueOrDefaultNullable(key);
    }

    /// <summary>
    /// Returns the extension field delimiter
    /// </summary>
    /// <returns>the extension field delimiter</returns>
    public virtual char GetExtensionFieldDelimiter()
    {
        return extensionFieldDelimiter;
    }

    /// <summary>
    /// Splits a extension field and returns the field / extension part as a <see cref="Pair{T1, T2}"/>. This method
    /// tries to split on the first occurrence of the extension field delimiter, if the delimiter is
    /// not present in the string the result will contain a <c>null</c> value for the extension
    /// key and the given field string as the field value. If the given extension field string contains
    /// no field identifier the result pair will carry the given default field as the field value.
    /// </summary>
    /// <param name="defaultField">the default query field</param>
    /// <param name="field">the extension field string</param>
    /// <returns>a <see cref="Pair{T1, T2}"/> with the field name as the <c>Pair.Cur</c> and the extension key as the
    ///     <c>Pair.Cud</c></returns>
    public virtual Pair<string, string> SplitExtensionField(string defaultField, string field)
    {
        int indexOf = field.IndexOf(this.extensionFieldDelimiter);
        if (indexOf < 0)
            return new Pair<string, string>(field, null);
        string indexField = indexOf == 0 ? defaultField : field.Substring(0, indexOf);
        string extensionKey = field.Substring(indexOf + 1);
        return new Pair<string, string>(indexField, extensionKey);
    }

    /// <summary>
    /// Escapes an extension field. The default implementation is equivalent to <c>QueryParser.Escape(string)</c>.
    /// </summary>
    /// <param name="extfield">the extension field identifier</param>
    /// <returns>the extension field identifier with all special chars escaped with a backslash
    ///     character.</returns>
    public virtual string EscapeExtensionField(string extfield)
    {
        return QueryParserBase.Escape(extfield);
    }

    /// <summary>
    /// <para>
    /// Builds an extension field string from a given extension key and the default query field. The
    /// default field and the key are delimited with the extension field delimiter character. This
    /// method makes no assumption about the order of the extension key and the field. By default the
    /// extension key is appended to the end of the returned string while the field is added to the
    /// beginning. Special Query characters are escaped in the result.
    /// </para>
    /// <para>
    /// Note: <see cref="Lucene.QueryParsers.Ext.Extensions"/> subclasses must maintain the contract between <see cref="BuildExtensionField(string)"/> and <see cref="SplitExtensionField(string, string)"/> where the latter
    /// inverts the former.
    /// </para>
    /// </summary>
    public virtual string BuildExtensionField(string extensionKey)
    {
        return BuildExtensionField(extensionKey, "");
    }

    /// <summary>
    /// <para>
    /// Builds an extension field string from a given extension key and the extensions field. The field
    /// and the key are delimited with the extension field delimiter character. This method makes no
    /// assumption about the order of the extension key and the field. By default the extension key is
    /// appended to the end of the returned string while the field is added to the beginning. Special
    /// Query characters are escaped in the result.
    /// </para>
    /// <para>
    /// Note: <see cref="Lucene.QueryParsers.Ext.Extensions"/> subclasses must maintain the contract between <see cref="BuildExtensionField(string, string)"/> and <see cref="SplitExtensionField(string, string)"/> where
    /// the latter inverts the former.
    /// </para>
    /// </summary>
    /// <param name="extensionKey">the extension key</param>
    /// <param name="field">the field to apply the extension on.</param>
    /// <returns>escaped extension field identifier</returns>
    /// <seealso cref="BuildExtensionField(string)">to use the default query field</seealso>
    public virtual string BuildExtensionField(string extensionKey, string field)
    {
        StringBuilder builder = new StringBuilder(field);
        builder.Append(this.extensionFieldDelimiter);
        builder.Append(extensionKey);
        return EscapeExtensionField(builder.ToString());
    }

    /// <summary>
    /// This class represents a generic pair.
    /// </summary>
    /// <remarks>
    /// <para>"&gt;the pairs first element</para>
    /// <para>"&gt;the pairs last element of the pair.</para>
    /// </remarks>
    public record Pair<TCur, TCud>(TCur cur, TCud cud)
    {
    }
}
