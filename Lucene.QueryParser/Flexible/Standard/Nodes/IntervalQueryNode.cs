using Lucene.Analysis;
using Lucene.Queries.Intervals;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;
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

namespace Lucene.QueryParsers.Flexible.Standard.Nodes;

/// <summary>
/// Node that represents an interval function.
/// </summary>
public class IntervalQueryNode : QueryNodeImpl, IFieldableNode
{
    private readonly IntervalFunction source;
    private string field;
    private Analyzer analyzer;
    public IntervalQueryNode(string field, IntervalFunction source)
    {
        this.field = field;
        this.source = Objects.RequireNonNull(source);
    }

    public virtual Query Query
    {
        get
        {
            Objects.RequireNonNull(this.field, "Field must not be null for interval queries.");
            Objects.RequireNonNull(analyzer, "Analyzer must not be null for interval queries.");
            return new IntervalQuery(this.field, source.ToIntervalSource(this.field, analyzer));
        }
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        return String.Format(Locale.Root, "{0}:{1}", field, source);
    }

    public override string ToString()
    {
        return ToQueryString(new EscapeQuerySyntaxImpl());
    }

    public virtual ICharSequence Field => this.field;

    public virtual void SetField(ICharSequence fieldName)
    {
        this.field = Objects.RequireNonNull(fieldName.ToString());
    }

    public override IntervalQueryNode CloneTree()
    {
        return new IntervalQueryNode(field, source);
    }

    public virtual void SetAnalyzer(Analyzer analyzer)
    {
        this.analyzer = Objects.RequireNonNull(analyzer, "Analyzer must not be null for interval queries.");
    }
}
