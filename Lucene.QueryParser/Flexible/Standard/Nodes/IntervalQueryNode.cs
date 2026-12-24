using Lucene.Analysis;
using Lucene.Queries.Intervals;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Parser;
using Lucene.Queryparser.Flexible.Standard.Nodes.Intervalfn;
using Lucene.Queryparser.Flexible.Standard.Parser;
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

namespace Lucene.Queryparser.Flexible.Standard.Nodes;

public class IntervalQueryNode : QueryNodeImpl, FieldableNode
{
    private readonly IntervalFunction source;
    private string field;
    private Analyzer analyzer;
    public IntervalQueryNode(string field, IntervalFunction source)
    {
        this.field = field;
        this.source = Objects.RequireNonNull(source);
    }

    public virtual Query GetQuery()
    {
        Objects.RequireNonNull(field, "Field must not be null for interval queries.");
        Objects.RequireNonNull(analyzer, "Analyzer must not be null for interval queries.");
        return new IntervalQuery(field, source.ToIntervalSource(field, analyzer));
    }

    public override ICharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        return String.Format(Locale.ROOT, "{0}:{1}", field, source);
    }

    public override string ToString()
    {
        return ToQueryString(new EscapeQuerySyntaxImpl());
    }

    public virtual ICharSequence GetField()
    {
        return field;
    }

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
