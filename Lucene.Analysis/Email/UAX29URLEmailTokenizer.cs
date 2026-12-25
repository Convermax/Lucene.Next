using Lucene.Analysis.Standard;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Email;

/// <summary>
/// This class implements Word Break rules from the Unicode Text Segmentation algorithm, as specified
/// in <see href="http://unicode.org/reports/tr29/">Unicode Standard Annex #29</see> URLs and email
/// addresses are also tokenized according to the relevant RFCs.
/// </summary>
public sealed class UAX29URLEmailTokenizer : Tokenizer
{
    /// <summary>
    /// A private instance of the JFlex-constructed scanner
    /// </summary>
    private readonly UAX29URLEmailTokenizerImpl scanner;
    /// <summary>
    /// Alpha/numeric token type
    /// </summary>
    public static readonly int Alphanum = 0;
    /// <summary>
    /// Numeric token type
    /// </summary>
    public static readonly int Num = 1;
    /// <summary>
    /// Southeast Asian token type
    /// </summary>
    public static readonly int SoutheastAsian = 2;
    /// <summary>
    /// Ideographic token type
    /// </summary>
    public static readonly int Ideographic = 3;
    /// <summary>
    /// Hiragana token type
    /// </summary>
    public static readonly int Hiragana = 4;
    /// <summary>
    /// Katakana token type
    /// </summary>
    public static readonly int Katakana = 5;
    /// <summary>
    /// Hangul token type
    /// </summary>
    public static readonly int Hangul = 6;
    /// <summary>
    /// URL token type
    /// </summary>
    public static readonly int Url = 7;
    /// <summary>
    /// Email token type
    /// </summary>
    public static readonly int Email = 8;
    /// <summary>
    /// Emoji token type.
    /// </summary>
    public static readonly int Emoji = 9;
    /// <summary>
    /// String token types that correspond to token type int constants
    /// </summary>
    public static readonly string[] TokenTypes = new string[]
    {
        StandardTokenizer.TokenTypes[StandardTokenizer.Alphanum],
        StandardTokenizer.TokenTypes[StandardTokenizer.Num],
        StandardTokenizer.TokenTypes[StandardTokenizer.SoutheastAsian],
        StandardTokenizer.TokenTypes[StandardTokenizer.Ideographic],
        StandardTokenizer.TokenTypes[StandardTokenizer.Hiragana],
        StandardTokenizer.TokenTypes[StandardTokenizer.Katakana],
        StandardTokenizer.TokenTypes[StandardTokenizer.Hangul],
        "<URL>",
        "<EMAIL>",
        StandardTokenizer.TokenTypes[StandardTokenizer.Emoji]
    };
    /// <summary>
    /// Absolute maximum sized token
    /// </summary>
    public static readonly int MaxTokenLengthLimit = 1024 * 1024;
    private int skippedPositions;
    private int maxTokenLength = StandardAnalyzer.DefaultMaxTokenLength;
    /// <summary>
    /// Set the max allowed token length. Tokens larger than this will be chopped up at this token
    /// length and emitted as multiple tokens. If you need to skip such large tokens, you could
    /// increase this max length, and then use <c>LengthFilter</c> to remove long tokens. The default
    /// is <see cref="UAX29URLEmailAnalyzer.DefaultMaxTokenLength"/>.
    /// </summary>
    /// <exception cref="ArgumentException">if the given length is outside of the range [1, <see cref="MaxTokenLengthLimit"/>].</exception>
    public void SetMaxTokenLength(int length)
    {
        if (length < 1)
        {
            throw new ArgumentException("maxTokenLength must be greater than zero");
        }
        else if (length > MaxTokenLengthLimit)
        {
            throw new ArgumentException("maxTokenLength may not exceed " + MaxTokenLengthLimit);
        }

        if (length != maxTokenLength)
        {
            this.maxTokenLength = length;
            scanner.SetBufferSize(length);
        }
    }

    /// <seealso cref="SetMaxTokenLength"/>
    public int GetMaxTokenLength()
    {
        return maxTokenLength;
    }

    /// <summary>
    /// Creates a new instance of the UAX29URLEmailTokenizer. Attaches the <c>input</c> to the
    /// newly created JFlex scanner.
    /// </summary>
    public UAX29URLEmailTokenizer()
    {
        this.scanner = GetScanner();
        Init();
    }

    /// <summary>
    /// Creates a new UAX29URLEmailTokenizer with a given <see cref="AttributeFactory"/>
    /// </summary>
    public UAX29URLEmailTokenizer(AttributeFactory factory) : base(factory)
    {
        this.scanner = GetScanner();
        Init();
    }

    private UAX29URLEmailTokenizerImpl GetScanner()
    {
        return new UAX29URLEmailTokenizerImpl(input);
    }

    private void Init()
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
    }

    // this tokenizer generates three attributes:
    // term offset, positionIncrement and type
    private ICharTermAttribute termAtt;
    private IOffsetAttribute offsetAtt;
    private IPositionIncrementAttribute posIncrAtt;
    private ITypeAttribute typeAtt;
    public override bool IncrementToken()
    {
        ClearAttributes();
        skippedPositions = 0;
        while (true)
        {
            int tokenType = scanner.GetNextToken();
            if (tokenType == UAX29URLEmailTokenizerImpl.Yyeof)
            {
                return false;
            }

            if (scanner.Yylength() <= maxTokenLength)
            {
                posIncrAtt.SetPositionIncrement(skippedPositions + 1);
                scanner.GetText(termAtt);
                int start = scanner.Yychar();
                offsetAtt.SetOffset(CorrectOffset(start), CorrectOffset(start + termAtt.Length));
                typeAtt.SetType(TokenTypes[tokenType]);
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
