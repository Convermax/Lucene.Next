using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Standard;

/// <summary>
/// <para>
/// A grammar-based tokenizer constructed with JFlex.
/// </para>
/// <para>
/// This class implements the Word Break rules from the Unicode Text Segmentation algorithm, as
/// specified in <see href="http://unicode.org/reports/tr29/">Unicode Standard Annex #29</see>.
/// </para>
/// <para>
/// Many applications have specific tokenizer needs. If this tokenizer does not suit your
/// application, please consider copying this source code directory to your project and maintaining
/// your own grammar-based tokenizer.
/// </para>
/// </summary>
public sealed class StandardTokenizer : Tokenizer
{
    /// <summary>
    /// A private instance of the JFlex-constructed scanner
    /// </summary>
    private StandardTokenizerImpl scanner;
    /// <summary>
    /// Alpha/numeric token type
    /// </summary>
    public static readonly int ALPHANUM = 0;
    /// <summary>
    /// Numeric token type
    /// </summary>
    public static readonly int NUM = 1;
    /// <summary>
    /// Southeast Asian token type
    /// </summary>
    public static readonly int SOUTHEAST_ASIAN = 2;
    /// <summary>
    /// Ideographic token type
    /// </summary>
    public static readonly int IDEOGRAPHIC = 3;
    /// <summary>
    /// Hiragana token type
    /// </summary>
    public static readonly int HIRAGANA = 4;
    /// <summary>
    /// Katakana token type
    /// </summary>
    public static readonly int KATAKANA = 5;
    /// <summary>
    /// Hangul token type
    /// </summary>
    public static readonly int HANGUL = 6;
    /// <summary>
    /// Emoji token type.
    /// </summary>
    public static readonly int EMOJI = 7;
    /// <summary>
    /// String token types that correspond to token type int constants
    /// </summary>
    public static readonly string[] TOKEN_TYPES = new string[]
    {
        "<ALPHANUM>",
        "<NUM>",
        "<SOUTHEAST_ASIAN>",
        "<IDEOGRAPHIC>",
        "<HIRAGANA>",
        "<KATAKANA>",
        "<HANGUL>",
        "<EMOJI>"
    };
    /// <summary>
    /// Absolute maximum sized token
    /// </summary>
    public static readonly int MAX_TOKEN_LENGTH_LIMIT = 1024 * 1024;
    private int skippedPositions;
    private int maxTokenLength = StandardAnalyzer.DEFAULT_MAX_TOKEN_LENGTH;
    /// <summary>
    /// Set the max allowed token length. Tokens larger than this will be chopped up at this token
    /// length and emitted as multiple tokens. If you need to skip such large tokens, you could
    /// increase this max length, and then use <c>LengthFilter</c> to remove long tokens. The default
    /// is <see cref="StandardAnalyzer.DEFAULT_MAX_TOKEN_LENGTH"/>.
    /// </summary>
    /// <exception cref="ArgumentException">if the given length is outside of the range [1, <see cref="MAX_TOKEN_LENGTH_LIMIT"/>].</exception>
    public void SetMaxTokenLength(int length)
    {
        if (length < 1)
        {
            throw new ArgumentException("maxTokenLength must be greater than zero");
        }
        else if (length > MAX_TOKEN_LENGTH_LIMIT)
        {
            throw new ArgumentException("maxTokenLength may not exceed " + MAX_TOKEN_LENGTH_LIMIT);
        }

        if (length != maxTokenLength)
        {
            maxTokenLength = length;
            scanner.SetBufferSize(length);
        }
    }

    /// <summary>
    /// Returns the current maximum token length
    /// </summary>
    /// <seealso cref="SetMaxTokenLength"/>
    public int GetMaxTokenLength()
    {
        return maxTokenLength;
    }

    /// <summary>
    /// <para>
    /// Creates a new instance of the <c>lucene.analysis.standard.StandardTokenizer</c>.
    /// Attaches the <c>input</c> to the newly created JFlex scanner.
    /// </para>
    /// <para>
    /// See http://issues.apache.org/jira/browse/LUCENE-1068
    /// </para>
    /// </summary>
    public StandardTokenizer()
    {
        Init();
    }

    /// <summary>
    /// Creates a new StandardTokenizer with a given <c>lucene.util.AttributeFactory</c>
    /// </summary>
    public StandardTokenizer(AttributeFactory factory) : base(factory)
    {
        Init();
    }

    private void Init()
    {
        this.scanner = new StandardTokenizerImpl(input);
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
    }

    // this tokenizer generates four attributes:
    // term offset, positionIncrement and type
    private ICharTermAttribute termAtt;
    private IOffsetAttribute offsetAtt;
    private IPositionIncrementAttribute posIncrAtt;
    private ITypeAttribute typeAtt;
    /*
     * (non-Javadoc)
     *
     * @see lucene.analysis.TokenStream#next()
     */
    public override bool IncrementToken()
    {
        ClearAttributes();
        skippedPositions = 0;
        while (true)
        {
            int tokenType = scanner.GetNextToken();
            if (tokenType == StandardTokenizerImpl.YYEOF)
            {
                return false;
            }

            if (scanner.Yylength() <= maxTokenLength)
            {
                posIncrAtt.SetPositionIncrement(skippedPositions + 1);
                scanner.GetText(termAtt);
                int start = scanner.Yychar();
                offsetAtt.SetOffset(CorrectOffset(start), CorrectOffset(start + termAtt.Length));
                typeAtt.SetType(StandardTokenizer.TOKEN_TYPES[tokenType]);
                return true;
            }
            else
                // When we skip a too-long term, we still increment the
                // position increment
                skippedPositions++;
        }
    }

    public override void End()
    {
        base.End();
        // set final offset
        int finalOffset = CorrectOffset(scanner.Yychar() + scanner.Yylength());
        offsetAtt.SetOffset(finalOffset, finalOffset);
        // adjust any skipped tokens
        posIncrAtt.SetPositionIncrement(posIncrAtt.GetPositionIncrement() + skippedPositions);
    }

    public override void Dispose()
    {
        base.Dispose();
        scanner.Yyreset(input);
    }

    public override void Reset()
    {
        base.Reset();
        scanner.Yyreset(input);
        skippedPositions = 0;
    }
}
