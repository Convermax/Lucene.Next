using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.NGram;

/// <summary>
/// <para>
/// Tokenizes the given token into n-grams of given size(s).
/// </para>
/// <para>
/// This <see cref="Lucene.Analysis.TokenFilter"/> create n-grams from the beginning edge of a input token.
/// </para>
/// <para>
/// As of Lucene 4.4, this filter handles correctly supplementary
/// characters.
/// </para>
/// </summary>
public sealed class EdgeNGramTokenFilter : TokenFilter
{
    public static readonly bool DEFAULT_PRESERVE_ORIGINAL = false;
    private readonly int minGram;
    private readonly int maxGram;
    private readonly bool preserveOriginal;
    private char[] curTermBuffer;
    private int curTermLength;
    private int curTermCodePointCount;
    private int curGramSize;
    private int curPosIncr;
    private State state;
    private readonly ICharTermAttribute termAtt;
    private readonly IPositionIncrementAttribute posIncrAtt;
    /// <summary>
    /// Creates an EdgeNGramTokenFilter that, for a given input term, produces all edge n-grams with
    /// lengths &gt;= minGram and &lt;= maxGram. Will optionally preserve the original term when its
    /// length is outside of the defined range.
    /// </summary>
    /// <param name="input"><see cref="Lucene.Analysis.TokenStream"/> holding the input to be tokenized</param>
    /// <param name="minGram">the minimum length of the generated n-grams</param>
    /// <param name="maxGram">the maximum length of the generated n-grams</param>
    /// <param name="preserveOriginal">Whether or not to keep the original term when it is outside the min/max
    ///     size range.</param>
    public EdgeNGramTokenFilter(TokenStream input, int minGram, int maxGram, bool preserveOriginal) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        if (minGram < 1)
        {
            throw new ArgumentException("minGram must be greater than zero");
        }

        if (minGram > maxGram)
        {
            throw new ArgumentException("minGram must not be greater than maxGram");
        }

        this.minGram = minGram;
        this.maxGram = maxGram;
        this.preserveOriginal = preserveOriginal;
    }

    /// <summary>
    /// Creates an EdgeNGramTokenFilter that produces edge n-grams of the given size.
    /// </summary>
    /// <param name="input"><see cref="Lucene.Analysis.TokenStream"/> holding the input to be tokenized</param>
    /// <param name="gramSize">the n-gram size to generate.</param>
    public EdgeNGramTokenFilter(TokenStream input, int gramSize) : this(input, gramSize, gramSize, DEFAULT_PRESERVE_ORIGINAL)
    {
    }

    public override bool IncrementToken()
    {
        while (true)
        {
            if (curTermBuffer == null)
            {
                if (!input.IncrementToken())
                {
                    return false;
                }

                state = CaptureState();
                curTermLength = termAtt.Length;
                curTermCodePointCount = Character.CodePointCount(termAtt, 0, curTermLength);
                curPosIncr += posIncrAtt.GetPositionIncrement();
                if (preserveOriginal && curTermCodePointCount < minGram)
                {
                    // Token is shorter than minGram, but we'd still like to keep it.
                    posIncrAtt.SetPositionIncrement(curPosIncr);
                    curPosIncr = 0;
                    return true;
                }

                curTermBuffer = (char[])termAtt.Buffer.Clone();
                curGramSize = minGram;
            }

            if (curGramSize <= curTermCodePointCount)
            {
                if (curGramSize <= maxGram)
                {
                    // curGramSize is between minGram and maxGram
                    RestoreState(state);
                    // first ngram gets increment, others don't
                    posIncrAtt.SetPositionIncrement(curPosIncr);
                    curPosIncr = 0;
                    int charLength = Character.OffsetByCodePoints(curTermBuffer, 0, curTermLength, 0, curGramSize);
                    termAtt.CopyBuffer(curTermBuffer, 0, charLength);
                    curGramSize++;
                    return true;
                }
                else if (preserveOriginal)
                {
                    // Token is longer than maxGram, but we'd still like to keep it.
                    RestoreState(state);
                    posIncrAtt.SetPositionIncrement(0);
                    termAtt.CopyBuffer(curTermBuffer, 0, curTermLength);
                    curTermBuffer = null;
                    return true;
                }
            }

            // Done with this input token, get next token on the next iteration.
            curTermBuffer = null;
        }
    }

    public override void Reset()
    {
        base.Reset();
        curTermBuffer = null;
        curPosIncr = 0;
    }

    public override void End()
    {
        base.End();
        posIncrAtt.SetPositionIncrement(curPosIncr);
    }
}
