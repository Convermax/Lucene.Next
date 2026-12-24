using System.Text;
using Lucene.Search;

namespace Lucene.Documents;

internal class LongRangeSlowRangeQuery : BinaryRangeFieldRangeQuery
{
    private readonly string field;
    private readonly long[] min;
    private readonly long[] max;
    internal LongRangeSlowRangeQuery(string field, long[] min, long[] max, RangeFieldQuery.QueryType queryType) : base(field, EncodeRanges(min, max), LongRange.BYTES, min.Length, queryType)
    {
        this.field = field;
        this.min = min;
        this.max = max;
    }

    public override bool Equals(Query obj)
    {
        if (SameClassAs(obj) == false)
        {
            return false;
        }

        LongRangeSlowRangeQuery that = (LongRangeSlowRangeQuery)(obj);
        return Objects.Equals(field, that.field) && Arrays.Equals(min, that.min) && Arrays.Equals(max, that.max);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + field.GetHashCode();
        h = 31 * h + Arrays.GetHashCode(min);
        h = 31 * h + Arrays.GetHashCode(max);
        return h;
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override string ToString(string field)
    {
        StringBuilder b = new StringBuilder();
        if (this.field.Equals(field) == false)
        {
            b.Append(this.field).Append(":");
        }

        return b.Append("[").Append(Arrays.ToString(min)).Append(" TO ").Append(Arrays.ToString(max)).Append("]").ToString();
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        return base.Rewrite(indexSearcher);
    }

    private static byte[] EncodeRanges(long[] min, long[] max)
    {
        byte[] result = new byte[2 * LongRange.BYTES * min.Length];
        LongRange.VerifyAndEncode(min, max, result);
        return result;
    }
}
