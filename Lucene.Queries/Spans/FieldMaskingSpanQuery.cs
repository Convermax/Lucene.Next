using System.Text;
using Lucene.Search;

namespace Lucene.Queries.Spans;

/// <summary>
/// <para>
/// Wrapper to allow <see cref="SpanQuery"/> objects participate in composite single-field SpanQueries by
/// 'lying' about their search field. That is, the masked SpanQuery will function as normal, but
/// <see cref="SpanQuery.GetField()"/> simply hands back the value supplied in this class's constructor.
/// </para>
/// <para>
/// This can be used to support Queries like <see cref="SpanNearQuery"/> or <see cref="SpanOrQuery"/> across
/// different fields, which is not ordinarily permitted.
/// </para>
/// <para>
/// This can be useful for denormalized relational data: for example, when indexing a document
/// with conceptually many 'children':
/// </para>
/// <code>
///  teacherid: 1
///  studentfirstname: james
///  studentsurname: jones
///
///  teacherid: 2
///  studenfirstname: james
///  studentsurname: smith
///  studentfirstname: sally
///  studentsurname: jones
/// </code>
/// <para>
/// a SpanNearQuery with a slop of 0 can be applied across two <see cref="SpanTermQuery"/> objects as
/// follows:
/// </para>
/// <code>
///    SpanQuery q1  = new SpanTermQuery(new Term("studentfirstname", "james"));
///    SpanQuery q2  = new SpanTermQuery(new Term("studentsurname", "jones"));
///    SpanQuery q2m = new FieldMaskingSpanQuery(q2, "studentfirstname");
///    Query q = new SpanNearQuery(new SpanQuery[]{q1, q2m}, -1, false);
/// </code>
/// <para>
/// to search for 'studentfirstname:james studentsurname:jones' and find teacherid 1 without matching
/// teacherid 2 (which has a 'james' in position 0 and 'jones' in position 1).
/// </para>
/// <para>
/// Note: as <c>GetField()</c> returns the masked field, scoring will be done using the
/// Similarity and field statistics of the field name supplied, but with the term statistics of the
/// real field. This may lead to exceptions, poor performance, and unexpected scoring behavior.
/// </para>
/// </summary>
public sealed class FieldMaskingSpanQuery : SpanQuery
{
    private readonly SpanQuery maskedQuery;
    private readonly string field;
    public FieldMaskingSpanQuery(SpanQuery maskedQuery, string maskedField)
    {
        this.maskedQuery = Objects.RequireNonNull(maskedQuery);
        this.field = Objects.RequireNonNull(maskedField);
    }

    public override string GetField()
    {
        return field;
    }

    public SpanQuery GetMaskedQuery()
    {
        return maskedQuery;
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return maskedQuery.CreateWeight(searcher, scoreMode, boost);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        SpanQuery rewritten = (SpanQuery)maskedQuery.Rewrite(indexSearcher);
        if (rewritten != maskedQuery)
        {
            return new FieldMaskingSpanQuery(rewritten, field);
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            maskedQuery.Visit(visitor.GetSubVisitor(BooleanClause.Occur.MUST, this));
        }
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("mask(");
        buffer.Append(maskedQuery.ToString(field));
        buffer.Append(")");
        buffer.Append(" as ");
        buffer.Append(this.field);
        return buffer.ToString();
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((FieldMaskingSpanQuery)other);
    }

    private bool EqualsTo(FieldMaskingSpanQuery other)
    {
        return GetField().Equals(other.GetField()) && GetMaskedQuery().Equals(other.GetMaskedQuery());
    }

    public override int GetHashCode()
    {
        return ClassHash() ^ GetMaskedQuery().GetHashCode() ^ GetField().GetHashCode();
    }
}
