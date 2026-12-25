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
/// This interface should be implemented by a <see cref="IQueryNode"/> that represents some kind of range
/// query.
/// </summary>
public interface IRangeQueryNode<T> : IFieldableNode
{
    T LowerBound { get; }
    T UpperBound { get; }
    bool IsLowerInclusive { get; }
    bool IsUpperInclusive { get; }
}
