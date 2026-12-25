using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.Search;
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

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// This interface should be implemented by every class that wants to build <see cref="Query"/> objects
/// from <see cref="IQueryNode"/> objects.
/// </summary>
/// <seealso cref="IQueryBuilder"/>
/// <seealso cref="QueryTreeBuilder"/>
public interface IStandardQueryBuilder : IQueryBuilder
{
    Query Build(IQueryNode queryNode);
}
