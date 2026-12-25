using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Removes words that are too long or too short from the stream.
/// </para>
/// <para>
/// Note: Length is calculated as the number of UTF-16 code units.
/// </para>
/// </summary>
public sealed class LengthFilter : FilteringTokenFilter
{
    private readonly int min;
    private readonly int max;
    private readonly ICharTermAttribute termAtt;
    /// <summary>
    /// Create a new <see cref="Lucene.Analysis.Miscellaneous.LengthFilter"/>. This will filter out tokens whose <see cref="ICharTermAttribute"/>
    /// is either too short (<c>ChartermAttribute.Length</c> &lt; min) or too long (<c>ChartermAttribute.Length</c> &gt; max).
    /// </summary>
    /// <param name="in">the <see cref="Lucene.Analysis.TokenStream"/> to consume</param>
    /// <param name="min">the minimum length</param>
    /// <param name="max">the maximum length</param>
    public LengthFilter(TokenStream @in, int min, int max) : base(@in)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        if (min < 0)
        {
            throw new ArgumentException("minimum length must be greater than or equal to zero");
        }

        if (min > max)
        {
            throw new ArgumentException("maximum length must not be greater than minimum length");
        }

        this.min = min;
        this.max = max;
    }

    protected override bool Accept()
    {
        int len = termAtt.Length;
        return (len >= min && len <= max);
    }
}
