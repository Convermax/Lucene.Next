namespace Lucene.QueryParsers.Flexible.Standard.Config;

public class PointsConfig
{
    private NumberFormat format;
    private Type type;

    public PointsConfig(NumberFormat format, Type type)
    {
        NumberFormat = format;
        Type = type;
    }

    public virtual NumberFormat NumberFormat
    {
        get => format;
        set
        {
            if (value == null)
            {
                throw new ArgumentException("format must not be null!");
            }

            this.format = value;
        }
    }

    public virtual Type Type
    {
        get => type;
        set
        {
            if (value == null)
            {
                throw new ArgumentException("type must not be null!");
            }

            if (typeof(int) != value && typeof(long) != value && typeof(float) != value && typeof(double) != value)
            {
                throw new ArgumentException("unsupported numeric type: " + value);
            }

            this.type = value;
        }
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 1;
        result = prime * result + format.GetHashCode();
        result = prime * result + type.GetHashCode();
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null)
            return false;
        if (GetType() != obj.GetType())
            return false;
        PointsConfig other = (PointsConfig)obj;
        if (!format.Equals(other.format))
            return false;
        if (!type.Equals(other.type))
            return false;
        return true;
    }
}
