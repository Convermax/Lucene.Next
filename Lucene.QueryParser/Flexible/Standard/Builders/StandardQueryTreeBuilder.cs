using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Builders;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Standard.Nodes;
using Lucene.Queryparser.Flexible.Standard.Processors;
using Lucene.Search;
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

namespace Lucene.Queryparser.Flexible.Standard.Builders;

public class StandardQueryTreeBuilder : QueryTreeBuilder, StandardQueryBuilder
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

    public override Query Build(QueryNode queryNode)
    {
        return (Query)(base.Build(queryNode));
    }
}
