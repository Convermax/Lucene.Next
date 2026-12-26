using System.Globalization;

namespace Lucene.Support;

public class Locale
{
    private readonly CultureInfo currentCulture;

    public Locale(CultureInfo currentCulture)
    {
        this.currentCulture = currentCulture;
    }

    public static implicit operator CultureInfo(Locale locale) => locale.currentCulture;

    public static implicit operator Locale(CultureInfo culture) => new Locale(culture);

    public static CultureInfo Root => CultureInfo.InvariantCulture;
    public static CultureInfo English => CultureInfo.InvariantCulture;
    public static CultureInfo Japanese => CultureInfo.GetCultureInfo("ja");
    // looked up only where it is used: a container without ICU does not have it, and everything else works there
    public static CultureInfo Us => CultureInfo.GetCultureInfo("en-US");

    public static Locale[] GetAvailableLocales()
    {
        return CultureInfo.GetCultures(CultureTypes.AllCultures)
            .Select(c => new Locale(c))
            .ToArray();
    }

    public static Locale Default
    {
        get => new Locale(CultureInfo.CurrentCulture);
        set => CultureInfo.CurrentCulture = value.currentCulture;
    }

    public string GetLanguage() => currentCulture.TwoLetterISOLanguageName;

    public string ToLanguageTag() => currentCulture.Name;

    public override string ToString() => currentCulture.Name.Replace('-', '_');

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
            // .NET takes en_US too
            if (languageTag.Contains('_'))
                throw new ArgumentException("Invalid subtag: " + languageTag);

            this.languageTag = languageTag;
            return this;
        }
    }
}

public static class LocaleExtensions
{
    public static string GetLanguage(this CultureInfo culture) => culture.TwoLetterISOLanguageName;

    public static string ToLanguageTag(this CultureInfo culture) => culture.Name;
}
