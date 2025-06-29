
using System.Globalization;

namespace J2N;
public class Locale
{
    private CultureInfo currentCulture;

    public Locale(CultureInfo currentCulture)
    {
        this.currentCulture = currentCulture;
    }

    public static CultureInfo? ROOT { get; set; } = CultureInfo.InvariantCulture;
    public static IFormatProvider? ENGLISH { get; set; }
    public static CultureInfo US { get; set; } = CultureInfo.GetCultureInfo("US");

    public static Locale[] GetAvailableLocales()
    {
        throw new NotImplementedException();
    }

    public static Locale GetDefault()
    {
        return new Locale(CultureInfo.CurrentCulture);
    }

    public static void SetDefault(Locale savedLocale)
    {
        throw new NotImplementedException();
    }

    public string ToLanguageTag()
    {
        throw new NotImplementedException();
    }
    public class Builder
    {
        public Builder()
        {
        }

        public Locale Build()
        {
            throw new NotImplementedException();
        }

        public Builder SetLanguageTag(string languageTag)
        {
            throw new NotImplementedException();
        }
    }
}