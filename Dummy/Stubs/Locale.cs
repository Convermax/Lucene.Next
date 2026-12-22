using System.Globalization;
using System.Linq;

namespace J2N;

public class Locale
{
    private readonly CultureInfo currentCulture;

    public Locale(CultureInfo currentCulture)
    {
        this.currentCulture = currentCulture;
    }

    public CultureInfo CultureInfo => currentCulture;

    public static implicit operator CultureInfo(Locale locale) => locale.currentCulture;

    public static implicit operator Locale(CultureInfo culture) => new Locale(culture);

    public static CultureInfo? ROOT { get; set; } = CultureInfo.InvariantCulture;
    public static IFormatProvider? ENGLISH { get; set; } = CultureInfo.InvariantCulture;
    public static CultureInfo US { get; set; } = CultureInfo.GetCultureInfo("en-US");

    public static Locale[] GetAvailableLocales()
    {
        return CultureInfo.GetCultures(CultureTypes.AllCultures)
            .Select(c => new Locale(c))
            .ToArray();
    }

    public static Locale GetDefault() => new Locale(CultureInfo.CurrentCulture);

    public static void SetDefault(Locale savedLocale)
    {
        CultureInfo.CurrentCulture = savedLocale.currentCulture;
    }

    public string ToLanguageTag() => currentCulture.Name;

    public class Builder
    {
        private string languageTag = "";

        public Locale Build()
        {
            return new Locale(string.IsNullOrEmpty(languageTag)
                ? CultureInfo.InvariantCulture
                : CultureInfo.GetCultureInfo(languageTag));
        }

        public Builder SetLanguageTag(string languageTag)
        {
            this.languageTag = languageTag;
            return this;
        }
    }
}
