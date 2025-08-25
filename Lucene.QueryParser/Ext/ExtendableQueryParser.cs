using Lucene.Analysis;
using Lucene.Queryparser.Classic;
using static Lucene.Queryparser.Ext.Extensions;
using Lucene.Search;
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
        ParserExtension extension = this.extensions.GetExtension(splitExtensionField.Cud());
        if (extension != null)
        {
            return extension.Parse(new ExtensionQuery(this, splitExtensionField.Cur(), queryText));
        }

        return base.GetFieldQuery(field, queryText, quoted);
    }
}