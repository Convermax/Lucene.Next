using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.CommonGrams;

/// <summary>
/// Construct bigrams for frequently occurring terms while indexing. Single terms are still indexed
/// too, with bigrams overlaid. This is achieved through the use of <c>PositionIncrementAttribute.SetPositionIncrement(int)</c>. Bigrams have a type of <c>GRAM_TYPE</c>
/// Example:
///
/// <list type="bullet">
/// <item><description>input:"the quick brown fox"</description></item>
/// <item><description>output:|"the","the-quick"|"brown"|"fox"|</description></item>
/// <item><description>"the-quick" has a position increment of 0 so it is in the same position as "the"
///       "the-quick" has a term.type() of "gram"</description></item>
/// </list>
/// </summary>
[IgnoreRandomChains(reason: "LUCENE-4983")]
public sealed class CommonGramsFilter : TokenFilter
{
    public static readonly string GRAM_TYPE = "gram";
    private static readonly char SEPARATOR = '_';
    private readonly CharArraySet commonWords;
    private readonly StringBuilder buffer = new StringBuilder();
    private readonly ICharTermAttribute termAttribute;
    private readonly IOffsetAttribute offsetAttribute;
    private readonly ITypeAttribute typeAttribute;
    private readonly IPositionIncrementAttribute posIncAttribute;
    private readonly IPositionLengthAttribute posLenAttribute;
    private int lastStartOffset;
    private bool lastWasCommon;
    private State savedState;
    /// <summary>
    /// Construct a token stream filtering the given input using a Set of common words to create
    /// bigrams. Outputs both unigrams with position increment and bigrams with position increment 0
    /// type=gram where one or both of the words in a potential bigram are in the set of common words .
    /// </summary>
    /// <param name = "input">TokenStream input in filter chain</param>
    /// <param name = "commonWords">The set of common words.</param>
    public CommonGramsFilter(TokenStream input, CharArraySet commonWords) : base(input)
    {
        this.commonWords = commonWords;
        termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        offsetAttribute = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        typeAttribute = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        posIncAttribute = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        posLenAttribute = AddAttribute<IPositionLengthAttribute>(typeof(IPositionLengthAttribute));
    }

    /// <summary>
    /// <para>
    /// Inserts bigrams for common words into a token stream. For each input token, output the token.
    /// If the token and/or the following token are in the list of common words also output a bigram
    /// with position increment 0 and type="gram"
    /// </para>
    /// <para>
    /// TODO:Consider adding an option to not emit unigram stopwords as in CDL XTF BigramStopFilter,
    /// CommonGramsQueryFilter would need to be changed to work with this.
    /// </para>
    /// <para>
    /// TODO: Consider optimizing for the case of three commongrams i.e "man of the year" normally
    /// produces 3 bigrams: "man-of", "of-the", "the-year" but with proper management of positions we
    /// could eliminate the middle bigram "of-the"and save a disk seek and a whole set of position
    /// lookups.
    /// </para>
    /// </summary>
    public override bool IncrementToken()
    {
        // get the next piece of input
        if (savedState != null)
        {
            RestoreState(savedState);
            savedState = null;
            SaveTermBuffer();
            return true;
        }
        else if (!input.IncrementToken())
        {
            return false;
        }

        /* We build n-grams before and after stopwords.
         * When valid, the buffer always contains at least the separator.
         * If it's empty, there is nothing before this stopword.
         */
        if (lastWasCommon || (IsCommon() && buffer.Length > 0))
        {
            savedState = CaptureState();
            GramToken();
            return true;
        }

        SaveTermBuffer();
        return true;
    }

    public override void Reset()
    {
        base.Reset();
        lastWasCommon = false;
        savedState = null;
        buffer.SetLength(0);
    }

    /// <summary>
    /// Determines if the current token is a common term
    /// </summary>
    /// <returns><c>true</c> if the current token is a common term, <c>false</c> otherwise</returns>
    private bool IsCommon()
    {
        return commonWords != null && commonWords.Contains(termAttribute.Buffer, 0, termAttribute.Length);
    }

    /// <summary>
    /// Saves this information to form the left part of a gram
    /// </summary>
    private void SaveTermBuffer()
    {
        buffer.SetLength(0);
        buffer.Append(termAttribute.Buffer, 0, termAttribute.Length);
        buffer.Append(SEPARATOR);
        lastStartOffset = offsetAttribute.StartOffset();
        lastWasCommon = IsCommon();
    }

    /// <summary>
    /// Constructs a compound token.
    /// </summary>
    private void GramToken()
    {
        buffer.Append(termAttribute.Buffer, 0, termAttribute.Length);
        int endOffset = offsetAttribute.EndOffset();
        ClearAttributes();
        int length = buffer.Length;
        char[] termText = termAttribute.Buffer;
        if (length > termText.Length)
        {
            termText = termAttribute.ResizeBuffer(length);
        }

        buffer.GetChars(0, length, termText, 0);
        termAttribute.SetLength(length);
        posIncAttribute.SetPositionIncrement(0);
        // bigram
        posLenAttribute.SetPositionLength(2);
        offsetAttribute.SetOffset(lastStartOffset, endOffset);
        typeAttribute.SetType(GRAM_TYPE);
        buffer.SetLength(0);
    }
}
