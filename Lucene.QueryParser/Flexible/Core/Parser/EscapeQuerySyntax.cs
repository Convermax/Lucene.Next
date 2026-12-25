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

namespace Lucene.QueryParsers.Flexible.Core.Parser;

/// <summary>
/// A parser needs to implement <see cref="IEscapeQuerySyntax"/> to allow the QueryNode to escape the
/// queries, when the toQueryString method is called.
/// </summary>
public interface IEscapeQuerySyntax
{
    /// <summary>
    /// Type of escaping: String for escaping syntax, NORMAL for escaping reserved words (like AND) in
    /// terms
    /// </summary>
    public enum Type
    {
        STRING,
        NORMAL
    }

    /// <summary>
    /// </summary>
    /// <param name = "text">- text to be escaped</param>
    /// <param name = "locale">- locale for the current query</param>
    /// <param name = "type">- select the type of escape operation to use</param>
    /// <returns>escaped text</returns>
    ICharSequence Escape(ICharSequence text, Locale locale, Type type);
}
