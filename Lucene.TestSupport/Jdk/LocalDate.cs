using System.Globalization;

namespace Lucene.Support;

public class LocalDate
{
    private DateTime dateTime;

    public LocalDate(DateTime dateTime)
    {
        this.dateTime = dateTime;
    }

    public static LocalDate From(DateTime dt)
    {
        return new LocalDate(DateTime.SpecifyKind(dt, DateTimeKind.Local));
    }

    public LocalDateTime AtStartOfDay()
    {
        return new LocalDateTime(dateTime.Date);
    }

    public override string ToString()
    {
        return dateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
