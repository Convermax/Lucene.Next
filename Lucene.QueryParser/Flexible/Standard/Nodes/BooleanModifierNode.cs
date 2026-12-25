using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Processors;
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
/// A <see cref="BooleanModifierNode"/> has the same behaviour as <see cref="ModifierQueryNode"/>, it only
/// indicates that this modifier was added by <see cref="BooleanQuery2ModifierNodeProcessor"/> and not by
/// the user.
/// </summary>
/// <seealso cref="ModifierQueryNode"/>
public class BooleanModifierNode : ModifierQueryNode
{
    public BooleanModifierNode(IQueryNode node, Modifier mod) : base(node, mod)
    {
    }
}
