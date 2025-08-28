using Lucene.Queryparser.Classic;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Ext;
public class Extensions
{
    private readonly IDictionary<string, ParserExtension> extensions = new J2N.Collections.Generic.Dictionary<string, ParserExtension>();
    private readonly char extensionFieldDelimiter;
    /// <summary>
    /// The default extension field delimiter character. This constant is set to ':'
    /// </summary>
    public static readonly char DEFAULT_EXTENSION_FIELD_DELIMITER = ':';
    /// <summary>
    /// Creates a new {@link Extensions} instance with the {@link #DEFAULT_EXTENSION_FIELD_DELIMITER}
    /// as a delimiter character.
    /// </summary>
    public Extensions() : this(DEFAULT_EXTENSION_FIELD_DELIMITER)
    {
    }

    /// <summary>
    /// Creates a new {@link Extensions} instance
    /// </summary>
    /// <param name = "extensionFieldDelimiter">the extensions field delimiter character</param>
    public Extensions(char extensionFieldDelimiter)
    {
        this.extensionFieldDelimiter = extensionFieldDelimiter;
    }

    /// <summary>
    /// Adds a new {@link ParserExtension} instance associated with the given key.
    /// </summary>
    /// <param name = "key">the parser extension key</param>
    /// <param name = "extension">the parser extension</param>
    public virtual void Add(string key, ParserExtension extension)
    {
        this.extensions.Put(key, extension);
    }

    /// <summary>
    /// Returns the {@link ParserExtension} instance for the given key or <code>null</code> if no
    /// extension can be found for the key.
    /// </summary>
    /// <param name = "key">the extension key</param>
    /// <returns>the {@link ParserExtension} instance for the given key or <code>null</code> if no
    ///     extension can be found for the key.</returns>
    public ParserExtension GetExtension(string key)
    {
        return this.extensions.GetValueOrDefaultNullable(key);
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
    /// Splits a extension field and returns the field / extension part as a {@link Pair}. This method
    /// tries to split on the first occurrence of the extension field delimiter, if the delimiter is
    /// not present in the string the result will contain a <code>null</code> value for the extension
    /// key and the given field string as the field value. If the given extension field string contains
    /// no field identifier the result pair will carry the given default field as the field value.
    /// </summary>
    /// <param name = "defaultField">the default query field</param>
    /// <param name = "field">the extension field string</param>
    /// <returns>a {@link Pair} with the field name as the {@link Pair#cur} and the extension key as the
    ///     {@link Pair#cud}</returns>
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
    /// Escapes an extension field. The default implementation is equivalent to {@link
    /// QueryParser#escape(String)}.
    /// </summary>
    /// <param name = "extfield">the extension field identifier</param>
    /// <returns>the extension field identifier with all special chars escaped with a backslash
    ///     character.</returns>
    public virtual string EscapeExtensionField(string extfield)
    {
        return QueryParserBase.Escape(extfield);
    }

    /// <summary>
    /// Builds an extension field string from a given extension key and the default query field. The
    /// default field and the key are delimited with the extension field delimiter character. This
    /// method makes no assumption about the order of the extension key and the field. By default the
    /// extension key is appended to the end of the returned string while the field is added to the
    /// beginning. Special Query characters are escaped in the result.
    /// 
    /// <p>Note: {@link Extensions} subclasses must maintain the contract between {@link
    /// #buildExtensionField(String)} and {@link #splitExtensionField(String, String)} where the latter
    /// inverts the former.
    /// </summary>
    public virtual string BuildExtensionField(string extensionKey)
    {
        return BuildExtensionField(extensionKey, "");
    }

    /// <summary>
    /// Builds an extension field string from a given extension key and the extensions field. The field
    /// and the key are delimited with the extension field delimiter character. This method makes no
    /// assumption about the order of the extension key and the field. By default the extension key is
    /// appended to the end of the returned string while the field is added to the beginning. Special
    /// Query characters are escaped in the result.
    /// 
    /// <p>Note: {@link Extensions} subclasses must maintain the contract between {@link
    /// #buildExtensionField(String, String)} and {@link #splitExtensionField(String, String)} where
    /// the latter inverts the former.
    /// </summary>
    /// <param name = "extensionKey">the extension key</param>
    /// <param name = "field">the field to apply the extension on.</param>
    /// <returns>escaped extension field identifier</returns>
    /// <remarks>@see#buildExtensionField(String) to use the default query field</remarks>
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
    /// <param name = "<Cur>">the pairs first element</param>
    /// <param name = "<Cud>">the pairs last element of the pair.</param>
    public record Pair<Cur, Cud>(Cur cur, Cud cud)
    {
    }
}