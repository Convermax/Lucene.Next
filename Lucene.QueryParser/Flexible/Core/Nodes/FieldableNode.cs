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
/// <para>
/// A query node implements <see cref="IFieldableNode"/> interface to indicate that its children and itself
/// are associated to a specific field.
/// </para>
/// <para>
/// If it has any children which also implements this interface, it must ensure the children are
/// associated to the same field.
/// </para>
/// </summary>
public interface IFieldableNode : IQueryNode
{
    /// <summary>
    /// </summary>
    /// <returns>name of the filed associated to the node and every node under it</returns>
    CharSequence Field { get; }
    /// <summary>
    /// Associates the node to a field.
    /// </summary>
    /// <param name = "fieldName">the field name</param>
    void SetField(ICharSequence fieldName);
}
