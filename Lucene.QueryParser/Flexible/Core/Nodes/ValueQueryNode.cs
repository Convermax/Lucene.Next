using Lucene.QueryParsers.Flexible.Core.Parser;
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

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

public interface ValueQueryNode<T> : QueryNode
{
    void SetValue(T value);
    T GetValue();
    /// <summary>
    /// This method is used to get the value converted to {@link String} and escaped using the given
    /// {@link EscapeQuerySyntax}. For example:
    ///
    /// <pre>
    /// new FieldQueryNode("FIELD", "(literal parens)", 0, 0).getTermEscaped(escaper);
    /// </pre>
    ///
    /// <p>returns
    ///
    /// <pre>
    /// \(literal\ parens\)
    /// </pre>
    /// </summary>
    /// <param name = "escaper">the {@link EscapeQuerySyntax} used to escape the value {@link String}</param>
    /// <returns>the value converted to {@link String} and escaped</returns>
    CharSequence GetTermEscaped(EscapeQuerySyntax escaper);
}
