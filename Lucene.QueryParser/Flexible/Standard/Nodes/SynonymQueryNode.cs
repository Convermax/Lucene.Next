using Lucene.QueryParsers.Flexible.Core.Nodes;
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

namespace Lucene.QueryParsers.Flexible.Standard.Nodes;

/// <summary>
/// <see cref="IQueryNode"/> for clauses that are synonym of each other.
/// </summary>
public class SynonymQueryNode : BooleanQueryNode
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SynonymQueryNode(IList<IQueryNode> clauses) : base(clauses)
    {
    }
}
