using Lucene.Analysis;
using Lucene.Queries.Intervals;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Standard.Nodes.IntervalFn;
using Lucene.QueryParsers.Flexible.Standard.Parser;
using Lucene.Search;
using System.Globalization;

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
        return CharBuffer.Wrap(string.Format(CultureInfo.InvariantCulture, "{0}:{1}", field, source));
    }

    public override string ToString()
    {
        return ToQueryString(new EscapeQuerySyntaxImpl()).ToString();
    }

    public virtual ICharSequence Field => this.field == null ? null : CharBuffer.Wrap(this.field);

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
