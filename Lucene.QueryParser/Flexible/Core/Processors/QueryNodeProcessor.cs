using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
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

namespace Lucene.QueryParsers.Flexible.Core.Processors;

/// <summary>
/// <para>
/// A <see cref="IQueryNodeProcessor"/> is an interface for classes that process a <see cref="IQueryNode"/> tree.
/// </para>
/// <para>
/// The implementor of this class should perform some operation on a query node tree and return
/// the same or another query node tree.
/// </para>
/// <para>
/// It also may carry a <see cref="QueryConfigHandler"/> object that contains configuration about the
/// query represented by the query tree or the collection/index where it's intended to be executed.
/// </para>
/// <para>
/// In case there is any <see cref="QueryConfigHandler"/> associated to the query tree to be processed,
/// it should be set using <c>QueryNodeProcessor.SetQueryConfigHandler(QueryConfigHandler)</c>
/// before <c>QueryNodeProcessor.Process(QueryNode)</c> is invoked.
/// </para>
/// </summary>
/// <seealso cref="IQueryNode"/>
/// <seealso cref="IQueryNodeProcessor"/>
/// <seealso cref="QueryConfigHandler"/>
public interface IQueryNodeProcessor
{
    /// <summary>
    /// Processes a query node tree. It may return the same or another query tree. I should never
    /// return <c>null</c>.
    /// </summary>
    /// <param name="queryTree">tree root node</param>
    /// <returns>the processed query tree</returns>
    IQueryNode Process(IQueryNode queryTree);
    /// <summary>
    /// Sets the <see cref="QueryConfigHandler"/> associated to the query tree.
    /// </summary>
    void SetQueryConfigHandler(QueryConfigHandler queryConfigHandler);
    /// <summary>
    /// Returns the <see cref="QueryConfigHandler"/> associated to the query tree if any, otherwise it
    /// returns <c>null</c>
    /// </summary>
    /// <returns>the <see cref="QueryConfigHandler"/> associated to the query tree if any, otherwise it
    ///     returns <c>null</c></returns>
    QueryConfigHandler GetQueryConfigHandler();
}
