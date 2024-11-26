
namespace System;
public class Locale
{
    public static IFormatProvider? ROOT { get; set; }
    public static IFormatProvider? ENGLISH { get; set; }

    public static Locale[] GetAvailableLocales()
    {
        throw new NotImplementedException();
    }

    public static Locale GetDefault()
    {
        throw new NotImplementedException();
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