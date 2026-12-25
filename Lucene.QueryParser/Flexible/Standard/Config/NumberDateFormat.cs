namespace Lucene.QueryParsers.Flexible.Standard.Config;

public class NumberDateFormat : NumberFormat
{
    private readonly DateFormat dateFormat;

    public NumberDateFormat(DateFormat dateFormat)
    {
        this.dateFormat = dateFormat;
    }

    public override string Format(Number number)
    {
        return dateFormat.Format(number.LongValue.AsMsDateTime());
    }

    public override Number Parse(string source)
    {
        DateTime date = dateFormat.Parse(source);
        return date.GetTime();
    }

    public override bool Equals(object obj)
    {
        return obj is NumberDateFormat other && Equals(dateFormat, other.dateFormat);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(GetType(), dateFormat);
    }
}
