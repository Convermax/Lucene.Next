using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Core.Processors;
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
/// A <see cref="DeletedQueryNode"/> represents a node that was deleted from the query node tree. It can be
/// removed from the tree using the <see cref="RemoveDeletedQueryNodesProcessor"/> processor.
/// </summary>
public class DeletedQueryNode : QueryNodeImpl
{
    public DeletedQueryNode()
    {
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escaper)
    {
        return "[DELETEDCHILD]";
    }

    public override string ToString()
    {
        return "<deleted/>";
    }

    public override IQueryNode CloneTree()
    {
        return base.CloneTree();
    }
}
