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

public class BooleanModifierNode : ModifierQueryNode
{
    public BooleanModifierNode(QueryNode node, Modifier mod) : base(node, mod)
    {
    }
}
