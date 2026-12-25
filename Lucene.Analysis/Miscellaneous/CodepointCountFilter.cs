using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Removes words that are too long or too short from the stream.
/// </para>
/// <para>
/// Note: Length is calculated as the number of Unicode codepoints.
/// </para>
/// </summary>
public sealed class CodepointCountFilter : FilteringTokenFilter
{
    private readonly int min;
    private readonly int max;
    private readonly ICharTermAttribute termAtt;
    /// <summary>
    /// Create a new <see cref="Lucene.Analysis.Miscellaneous.CodepointCountFilter"/>. This will filter out tokens whose <see cref="ICharTermAttribute"/> is either too short (<c>char.CodePointCount(char[], int, int)</c> &lt;
    /// min) or too long (<c>char.CodePointCount(char[], int, int)</c> &gt; max).
    /// </summary>
    /// <param name="in">the <see cref="Lucene.Analysis.TokenStream"/> to consume</param>
    /// <param name="min">the minimum length</param>
    /// <param name="max">the maximum length</param>
    public CodepointCountFilter(TokenStream @in, int min, int max) : base(@in)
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
        int max32 = termAtt.Length;
        int min32 = max32 >> 1;
        if (min32 >= min && max32 <= max)
        {
            // definitely within range
            return true;
        }
        else if (min32 > max || max32 < min)
        {
            // definitely not
            return false;
        }
        else
        {
            // we must count to be sure
            int len = Character.CodePointCount(termAtt.Buffer, 0, termAtt.Length);
            return (len >= min && len <= max);
        }
    }
}
