using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Builders;
using Lucene.QueryParsers.Flexible.Standard.Config;
using Lucene.QueryParsers.Flexible.Standard.Parser;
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

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

public class StandardQueryNodeProcessorPipeline : QueryNodeProcessorPipeline
{
    public StandardQueryNodeProcessorPipeline(QueryConfigHandler queryConfig) : base(queryConfig)
    {
        Add(new WildcardQueryNodeProcessor());
        Add(new MultiFieldQueryNodeProcessor());
        Add(new FuzzyQueryNodeProcessor());
        Add(new RegexpQueryNodeProcessor());
        Add(new MatchAllDocsQueryNodeProcessor());
        Add(new OpenRangeQueryNodeProcessor());
        Add(new PointQueryNodeProcessor());
        Add(new PointRangeQueryNodeProcessor());
        Add(new TermRangeQueryNodeProcessor());
        Add(new AllowLeadingWildcardProcessor());
        Add(new AnalyzerQueryNodeProcessor());
        Add(new PhraseSlopQueryNodeProcessor());
        // add(new GroupQueryNodeProcessor());
        Add(new BooleanQuery2ModifierNodeProcessor());
        Add(new NoChildOptimizationQueryNodeProcessor());
        Add(new RemoveDeletedQueryNodesProcessor());
        Add(new RemoveEmptyNonLeafQueryNodeProcessor());
        Add(new BooleanSingleChildOptimizationQueryNodeProcessor());
        Add(new DefaultPhraseSlopQueryNodeProcessor());
        Add(new BoostQueryNodeProcessor());
        Add(new MultiTermRewriteMethodProcessor());
        Add(new IntervalQueryNodeProcessor());
    }
}
