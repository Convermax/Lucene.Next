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
/// This interface should be implemented by <see cref="IQueryNode"/> that holds a field and an arbitrary
/// value.
/// </summary>
/// <seealso cref="IFieldableNode"/>
/// <seealso cref="IValueQueryNode{T}"/>
public interface IFieldValuePairQueryNode<T> : IFieldableNode, IValueQueryNode<T>
{
}
