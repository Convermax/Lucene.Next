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
/// A <see cref="MatchNoDocsQueryNode"/> indicates that a query node tree or subtree will not match any
/// documents if executed in the index.
/// </summary>
public class MatchNoDocsQueryNode : DeletedQueryNode
{
    public MatchNoDocsQueryNode()
    {
    }

    public override string ToString()
    {
        return "<matchNoDocsQueryNode/>";
    }
}
