using System.Globalization;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Factory for <see cref="DateRecognizerFilter"/>.
/// </para>
/// <code>
/// &lt;fieldType name="text_filter_none_date" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.DateRecognizerFilterFactory" datePattern="yyyy/mm/dd" locale="en-US" /&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// <para>
/// The <c>datePattern</c> is optional. If omitted, <see cref="DateRecognizerFilter"/> will be created
/// with the default date format of the system. The <c>locale</c> is optional and if omitted the
/// filter will be created with that of American English.
/// </para>
/// </summary>
/// <remarks>
/// <para>Since: 5.5.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class DateRecognizerFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "dateRecognizer";
    public static readonly string DatePattern = "datePattern";
    public static readonly string Locale = "locale";
    private readonly DateFormat dateFormat;
    private readonly CultureInfo locale;
    /// <summary>
    /// Creates a new DateRecognizerFilterFactory
    /// </summary>
    public DateRecognizerFilterFactory(Dictionary<string, string> args) : base(args)
    {
        this.locale = GetLocale(Get(args, Locale));
        this.dateFormat = GetDataFormat(Get(args, DatePattern));
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DateRecognizerFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new DateRecognizerFilter(input, dateFormat);
    }

    private static CultureInfo GetLocale(string localeStr)
    {
        if (localeStr == null)
        {
            return Lucene.Support.Locale.Us;
        }
        else
        {
            return new Lucene.Support.Locale.Builder().SetLanguageTag(localeStr).Build();
        }
    }

    public virtual DateFormat GetDataFormat(string datePattern)
    {
        if (datePattern != null)
        {
            return new SimpleDateFormat(datePattern, locale);
        }
        else
        {
            return DateFormat.GetDateInstance(DateFormat.Default, locale);
        }
    }
}
