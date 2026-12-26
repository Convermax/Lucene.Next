using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Filters all tokens that cannot be parsed to a date, using the provided <see cref="DateFormat"/>.
/// </summary>
public class DateRecognizerFilter : FilteringTokenFilter
{
    public static readonly string DateType = "date";
    private readonly ICharTermAttribute termAtt;
    private readonly DateFormat dateFormat;
    /// <summary>
    /// Uses <see cref="DateFormat.Default"/> and American English to create a <see cref="DateFormat"/>
    /// instance.
    /// </summary>
    public DateRecognizerFilter(TokenStream input) : this(input, null)
    {
    }

    public DateRecognizerFilter(TokenStream input, DateFormat dateFormat) : base(input)
    {
        this.termAtt = AddAttribute<ICharTermAttribute>();
        this.dateFormat = dateFormat != null ? dateFormat : DateFormat.GetDateInstance(DateFormat.Default, Locale.Us);
    }

    protected override bool Accept()
    {
        // We don't care about the date, just that the term can be parsed to one.
        return dateFormat.TryParse(termAtt.ToString(), out _);
    }
}
