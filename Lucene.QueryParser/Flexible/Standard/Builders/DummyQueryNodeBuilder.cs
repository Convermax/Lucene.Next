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
/// This builder does nothing. Commonly used for <see cref="IQueryNode"/> objects that are built by its
/// parent's builder.
/// </summary>
/// <seealso cref="IStandardQueryBuilder"/>
/// <seealso cref="QueryTreeBuilder"/>
public class DummyQueryNodeBuilder : IStandardQueryBuilder
{
    /// <summary>
    /// Constructs a <see cref="DummyQueryNodeBuilder"/> object.
    /// </summary>
    public DummyQueryNodeBuilder()
    {
    }

    /// <summary>
    /// <para>
    /// Always return <c>null</c>.
    /// </para>
    /// <para>
    /// return <c>null</c>
    /// </para>
    /// </summary>
    public virtual TermQuery Build(IQueryNode queryNode)
    {
        return null;
    }

    /// <summary>
    /// <para>
    /// Always return <c>null</c>.
    /// </para>
    /// <para>
    /// return <c>null</c>
    /// </para>
    /// </summary>
    Lucene.Search.Query Lucene.QueryParsers.Flexible.Standard.Builders.IStandardQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }

    /// <summary>
    /// <para>
    /// Always return <c>null</c>.
    /// </para>
    /// <para>
    /// return <c>null</c>
    /// </para>
    /// </summary>
    object Lucene.QueryParsers.Flexible.Core.Builders.IQueryBuilder.Build(Lucene.QueryParsers.Flexible.Core.Nodes.IQueryNode queryNode)
    {
        return Build(queryNode);
    }
}
