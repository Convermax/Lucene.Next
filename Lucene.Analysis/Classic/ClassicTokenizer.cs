using Lucene.Analysis.Standard;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Classic;

/// <summary>
/// <para>
/// A grammar-based tokenizer constructed with JFlex
/// </para>
/// <para>
/// This should be a good tokenizer for most European-language documents:
/// </para>
/// <list type="bullet">
/// <item><description>Splits words at punctuation characters, removing punctuation. However, a dot that's not
///       followed by whitespace is considered part of a token.</description></item>
/// <item><description>Splits words at hyphens, unless there's a number in the token, in which case the whole
///       token is interpreted as a product number and is not split.</description></item>
/// <item><description>Recognizes email addresses and internet hostnames as one token.</description></item>
/// </list>
/// <para>
/// Many applications have specific tokenizer needs. If this tokenizer does not suit your
/// application, please consider copying this source code directory to your project and maintaining
/// your own grammar-based tokenizer.
/// </para>
/// <para>
/// ClassicTokenizer was named StandardTokenizer in Lucene versions prior to 3.1. As of 3.1,
/// <see cref="StandardTokenizer"/> implements Unicode text segmentation, as specified by UAX#29.
/// </para>
/// </summary>
public sealed class ClassicTokenizer : Tokenizer
{
    /// <summary>
    /// A private instance of the JFlex-constructed scanner
    /// </summary>
    private ClassicTokenizerImpl scanner;
    public static readonly int ALPHANUM = 0;
    public static readonly int APOSTROPHE = 1;
    public static readonly int ACRONYM = 2;
    public static readonly int COMPANY = 3;
    public static readonly int EMAIL = 4;
    public static readonly int HOST = 5;
    public static readonly int NUM = 6;
    public static readonly int CJ = 7;
    public static readonly int ACRONYM_DEP = 8;
    /// <summary>
    /// String token types that correspond to token type int constants
    /// </summary>
    public static readonly string[] TOKEN_TYPES = new string[]
    {
        "<ALPHANUM>",
        "<APOSTROPHE>",
        "<ACRONYM>",
        "<COMPANY>",
        "<EMAIL>",
        "<HOST>",
        "<NUM>",
        "<CJ>",
        "<ACRONYM_DEP>"
    };
    private int skippedPositions;
    private int maxTokenLength = StandardAnalyzer.DEFAULT_MAX_TOKEN_LENGTH;
    /// <summary>
    /// Set the max allowed token length. Any token longer than this is skipped.
    /// </summary>
    public void SetMaxTokenLength(int length)
    {
        if (length < 1)
        {
            throw new ArgumentException("maxTokenLength must be greater than zero");
        }

        this.maxTokenLength = length;
    }

    /// <seealso cref="SetMaxTokenLength"/>
    public int GetMaxTokenLength()
    {
        return maxTokenLength;
    }

    /// <summary>
    /// <para>
    /// Creates a new instance of the <see cref="Lucene.Analysis.Classic.ClassicTokenizer"/>. Attaches the <c>input</c> to the
    /// newly created JFlex scanner.
    /// </para>
    /// <para>
    /// See http://issues.apache.org/jira/browse/LUCENE-1068
    /// </para>
    /// </summary>
    public ClassicTokenizer()
    {
        Init();
    }

    /// <summary>
    /// Creates a new ClassicTokenizer with a given <c>Lucene.Util.AttributeFactory</c>
    /// </summary>
    public ClassicTokenizer(AttributeFactory factory) : base(factory)
    {
        Init();
    }

    private void Init()
    {
        this.scanner = new ClassicTokenizerImpl(input);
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
    /*
     * (non-Javadoc)
     *
     * @see org.apache.lucene.analysis.TokenStream#next()
     */
    public override bool IncrementToken()
    {
        ClearAttributes();
        skippedPositions = 0;
        while (true)
        {
            int tokenType = scanner.GetNextToken();
            if (tokenType == ClassicTokenizerImpl.YYEOF)
            {
                return false;
            }

            if (scanner.Yylength() <= maxTokenLength)
            {
                posIncrAtt.SetPositionIncrement(skippedPositions + 1);
                scanner.GetText(termAtt);
                int start = scanner.Yychar();
                offsetAtt.SetOffset(CorrectOffset(start), CorrectOffset(start + termAtt.Length));
                if (tokenType == ClassicTokenizer.ACRONYM_DEP)
                {
                    typeAtt.SetType(ClassicTokenizer.TOKEN_TYPES[ClassicTokenizer.HOST]);
                    // remove extra '.'
                    termAtt.SetLength(termAtt.Length - 1);
                }
                else
                {
                    typeAtt.SetType(ClassicTokenizer.TOKEN_TYPES[tokenType]);
                }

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
