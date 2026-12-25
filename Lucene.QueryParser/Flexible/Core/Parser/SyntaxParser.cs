using Lucene.QueryParsers.Flexible.Core;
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

namespace Lucene.QueryParsers.Flexible.Core.Parser;

/// <summary>
/// A parser needs to implement <see cref="ISyntaxParser"/> interface
/// </summary>
public interface ISyntaxParser
{
    /// <summary>
    /// </summary>
    /// <param name = "query">- query data to be parsed</param>
    /// <param name = "field">- default field name</param>
    /// <returns>QueryNode tree</returns>
    IQueryNode Parse(ICharSequence query, ICharSequence field);
}
