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

/// <summary>
/// This interface should be implemented by <see cref="IQueryNode"/> that holds an arbitrary value.
/// </summary>
public interface IValueQueryNode<T> : IQueryNode
{
    void SetValue(T value);
    T Value { get; }
    /// <summary>
    /// <para>
    /// This method is used to get the value converted to <see cref="string"/> and escaped using the given
    /// <see cref="IEscapeQuerySyntax"/>. For example:
    /// </para>
    /// <code>
    /// new FieldQueryNode("FIELD", "(literal parens)", 0, 0).getTermEscaped(escaper);
    /// </code>
    /// <para>
    /// returns
    /// </para>
    /// <code>
    /// \(literal\ parens\)
    /// </code>
    /// </summary>
    /// <param name="escaper">the <see cref="IEscapeQuerySyntax"/> used to escape the value <see cref="string"/></param>
    /// <returns>the value converted to <see cref="string"/> and escaped</returns>
    CharSequence GetTermEscaped(IEscapeQuerySyntax escaper);
}
