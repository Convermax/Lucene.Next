using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Processors;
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
/// This query tree builder only defines the necessary map to build a <see cref="Query"/> tree object. It
/// should be used to generate a <see cref="Query"/> tree object from a query node tree processed by a
/// <see cref="StandardQueryNodeProcessorPipeline"/>.
/// </summary>
/// <seealso cref="QueryTreeBuilder"/>
/// <seealso cref="StandardQueryNodeProcessorPipeline"/>
public class StandardQueryTreeBuilder : QueryTreeBuilder, IStandardQueryBuilder
{
    public StandardQueryTreeBuilder()
    {
        SetBuilder(typeof(GroupQueryNode), new GroupQueryNodeBuilder());
        SetBuilder(typeof(FieldQueryNode), new FieldQueryNodeBuilder());
        SetBuilder(typeof(BooleanQueryNode), new BooleanQueryNodeBuilder());
        SetBuilder(typeof(FuzzyQueryNode), new FuzzyQueryNodeBuilder());
        SetBuilder(typeof(PointQueryNode), new DummyQueryNodeBuilder());
        SetBuilder(typeof(PointRangeQueryNode), new PointRangeQueryNodeBuilder());
        SetBuilder(typeof(BoostQueryNode), new BoostQueryNodeBuilder());
        SetBuilder(typeof(ModifierQueryNode), new ModifierQueryNodeBuilder());
        SetBuilder(typeof(WildcardQueryNode), new WildcardQueryNodeBuilder());
        SetBuilder(typeof(TokenizedPhraseQueryNode), new PhraseQueryNodeBuilder());
        SetBuilder(typeof(MatchNoDocsQueryNode), new MatchNoDocsQueryNodeBuilder());
        SetBuilder(typeof(PrefixWildcardQueryNode), new PrefixWildcardQueryNodeBuilder());
        SetBuilder(typeof(TermRangeQueryNode), new TermRangeQueryNodeBuilder());
        SetBuilder(typeof(RegexpQueryNode), new RegexpQueryNodeBuilder());
        SetBuilder(typeof(SlopQueryNode), new SlopQueryNodeBuilder());
        SetBuilder(typeof(SynonymQueryNode), new SynonymQueryNodeBuilder());
        SetBuilder(typeof(MultiPhraseQueryNode), new MultiPhraseQueryNodeBuilder());
        SetBuilder(typeof(MatchAllDocsQueryNode), new MatchAllDocsQueryNodeBuilder());
        SetBuilder(typeof(MinShouldMatchNode), new MinShouldMatchNodeBuilder());
        SetBuilder(typeof(IntervalQueryNode), new IntervalQueryNodeBuilder());
    }

    public override Query Build(IQueryNode queryNode)
    {
        return (Query)(base.Build(queryNode));
    }
}
