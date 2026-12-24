using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Core.Nodes;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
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
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Flexible.Core.Processors;

public interface QueryNodeProcessor
{
    /// <summary>
    /// Processes a query node tree. It may return the same or another query tree. I should never
    /// return <code>null</code>.
    /// </summary>
    /// <param name = "queryTree">tree root node</param>
    /// <returns>the processed query tree</returns>
    QueryNode Process(QueryNode queryTree);
    /// <summary>
    /// Sets the {@link QueryConfigHandler} associated to the query tree.
    /// </summary>
    void SetQueryConfigHandler(QueryConfigHandler queryConfigHandler);
    /// <summary>
    /// Returns the {@link QueryConfigHandler} associated to the query tree if any, otherwise it
    /// returns <code>null</code>
    /// </summary>
    /// <returns>the {@link QueryConfigHandler} associated to the query tree if any, otherwise it
    ///     returns <code>null</code></returns>
    QueryConfigHandler GetQueryConfigHandler();
}
