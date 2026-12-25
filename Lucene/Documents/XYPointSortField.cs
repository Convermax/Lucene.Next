using System.Text;
using Lucene.Search;

namespace Lucene.Documents;

/// <summary>
/// Sorts by distance from an origin location.
/// </summary>
internal sealed class XYPointSortField : SortField
{
    internal readonly float x;
    internal readonly float y;
    internal XYPointSortField(string field, float x, float y) : base(field, SortFieldType.CUSTOM, false, double.PositiveInfinity)
    {
        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        this.x = x;
        this.y = y;
    }

    public override FieldComparator GetComparator(int numHits, Pruning pruning)
    {
        return new XYPointDistanceComparator(GetField(), x, y, numHits);
    }

    public override object GetMissingValue()
    {
        return base.GetMissingValue();
    }

    public double GetMissingValueD()
    {
        return (double)base.GetMissingValue();
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        long temp;
        temp = FloatUtils.FloatToIntBits(x);
        result = prime * result + (int)(temp ^ (temp >>> 32));
        temp = FloatUtils.FloatToIntBits(y);
        result = prime * result + (int)(temp ^ (temp >>> 32));
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (((object)this).GetType() != obj.GetType())
            return false;
        XYPointSortField other = (XYPointSortField)obj;
        if (x != other.x || y != other.y)
            return false;
        return true;
    }

    public override string ToString()
    {
        StringBuilder builder = new StringBuilder();
        builder.Append("<distance:");
        builder.Append('"');
        builder.Append(GetField());
        builder.Append('"');
        builder.Append(" x=");
        builder.Append(JavaText.Format(x));
        builder.Append(" y=");
        builder.Append(JavaText.Format(y));
        if (double.PositiveInfinity != (double)GetMissingValue())
        {
            builder.Append(" missingValue=").Append(JavaText.Format(GetMissingValueD()));
        }

        builder.Append('>');
        return builder.ToString();
    }
}
