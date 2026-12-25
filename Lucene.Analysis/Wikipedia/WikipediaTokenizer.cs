using System.Text;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Wikipedia;

/// <summary>
/// Extension of StandardTokenizer that is aware of Wikipedia syntax. It is based off of the
/// Wikipedia tutorial available at http://en.wikipedia.org/wiki/Wikipedia:Tutorial, but it may not
/// be complete.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
[IgnoreRandomChains(reason: "TODO: it seems to mess up offsets!?")]
public sealed class WikipediaTokenizer : Tokenizer
{
    public static readonly string INTERNAL_LINK = "il";
    public static readonly string EXTERNAL_LINK = "el";
    // The URL part of the link, i.e. the first token
    public static readonly string EXTERNAL_LINK_URL = "elu";
    public static readonly string CITATION = "ci";
    public static readonly string CATEGORY = "c";
    public static readonly string BOLD = "b";
    public static readonly string ITALICS = "i";
    public static readonly string BOLD_ITALICS = "bi";
    public static readonly string HEADING = "h";
    public static readonly string SUB_HEADING = "sh";
    public static readonly int ALPHANUM_ID = 0;
    public static readonly int APOSTROPHE_ID = 1;
    public static readonly int ACRONYM_ID = 2;
    public static readonly int COMPANY_ID = 3;
    public static readonly int EMAIL_ID = 4;
    public static readonly int HOST_ID = 5;
    public static readonly int NUM_ID = 6;
    public static readonly int CJ_ID = 7;
    public static readonly int INTERNAL_LINK_ID = 8;
    public static readonly int EXTERNAL_LINK_ID = 9;
    public static readonly int CITATION_ID = 10;
    public static readonly int CATEGORY_ID = 11;
    public static readonly int BOLD_ID = 12;
    public static readonly int ITALICS_ID = 13;
    public static readonly int BOLD_ITALICS_ID = 14;
    public static readonly int HEADING_ID = 15;
    public static readonly int SUB_HEADING_ID = 16;
    public static readonly int EXTERNAL_LINK_URL_ID = 17;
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
        INTERNAL_LINK,
        EXTERNAL_LINK,
        CITATION,
        CATEGORY,
        BOLD,
        ITALICS,
        BOLD_ITALICS,
        HEADING,
        SUB_HEADING,
        EXTERNAL_LINK_URL
    };
    /// <summary>
    /// Only output tokens
    /// </summary>
    public static readonly int TOKENS_ONLY = 0;
    /// <summary>
    /// Only output untokenized tokens, which are tokens that would normally be split into several
    /// tokens
    /// </summary>
    public static readonly int UNTOKENIZED_ONLY = 1;
    /// <summary>
    /// Output the both the untokenized token and the splits
    /// </summary>
    public static readonly int BOTH = 2;
    /// <summary>
    /// This flag is used to indicate that the produced "Token" would, if <see cref="TOKENS_ONLY"/> was
    /// used, produce multiple tokens.
    /// </summary>
    public static readonly int UNTOKENIZED_TOKEN_FLAG = 1;
    /// <summary>
    /// A private instance of the JFlex-constructed scanner
    /// </summary>
    private readonly WikipediaTokenizerImpl scanner;
    private int tokenOutput = TOKENS_ONLY;
    private ISet<string> untokenizedTypes = Collections.EmptySet<string>();
    private IEnumerator<AttributeSource.State> tokens = null;
    private IOffsetAttribute offsetAtt;
    private ITypeAttribute typeAtt;
    private IPositionIncrementAttribute posIncrAtt;
    private ICharTermAttribute termAtt;
    private Lucene.Analysis.TokenAttributes.IFlagsAttribute flagsAtt;
    private bool first;
    /// <summary>
    /// Creates a new instance of the <see cref="Lucene.Analysis.Wikipedia.WikipediaTokenizer"/>. Attaches the <c>input</c> to a
    /// newly created JFlex scanner.
    /// </summary>
    public WikipediaTokenizer() : this(TOKENS_ONLY, Collections.EmptySet<string>())
    {
    }

    /// <summary>
    /// Creates a new instance of the <c>Lucene.Analysis.Wikipedia.WikipediaTokenizer</c>.
    /// Attaches the <c>input</c> to the newly created JFlex scanner.
    /// </summary>
    /// <param name="tokenOutput">One of <see cref="TOKENS_ONLY"/>, <see cref="UNTOKENIZED_ONLY"/>, <see cref="BOTH"/></param>
    public WikipediaTokenizer(int tokenOutput, ISet<string> untokenizedTypes)
    {
        this.scanner = new WikipediaTokenizerImpl(this.input);
        Init(tokenOutput, untokenizedTypes);
    }

    /// <summary>
    /// Creates a new instance of the <c>Lucene.Analysis.Wikipedia.WikipediaTokenizer</c>.
    /// Attaches the <c>input</c> to the newly created JFlex scanner. Uses the given <c>Lucene.Util.AttributeFactory</c>.
    /// </summary>
    /// <param name="tokenOutput">One of <see cref="TOKENS_ONLY"/>, <see cref="UNTOKENIZED_ONLY"/>, <see cref="BOTH"/></param>
    public WikipediaTokenizer(AttributeFactory factory, int tokenOutput, ISet<string> untokenizedTypes) : base(factory)
    {
        this.scanner = new WikipediaTokenizerImpl(this.input);
        Init(tokenOutput, untokenizedTypes);
    }

    private void Init(int tokenOutput, ISet<string> untokenizedTypes)
    {
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
        posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        flagsAtt = AddAttribute<TokenAttributes.IFlagsAttribute>(typeof(Lucene.Analysis.TokenAttributes.IFlagsAttribute));

        // TODO: cutover to enum
        if (tokenOutput != TOKENS_ONLY && tokenOutput != UNTOKENIZED_ONLY && tokenOutput != BOTH)
        {
            throw new ArgumentException("tokenOutput must be TOKENS_ONLY, UNTOKENIZED_ONLY or BOTH");
        }

        this.tokenOutput = tokenOutput;
        this.untokenizedTypes = untokenizedTypes;
    }

    /*
     * (non-Javadoc)
     *
     * @see org.apache.lucene.analysis.TokenStream#next()
     */
    public override bool IncrementToken()
    {
        if (tokens != null && tokens.MoveNext())
        {
            AttributeSource.State state = tokens.Current;
            RestoreState(state);
            return true;
        }

        ClearAttributes();
        int tokenType = scanner.GetNextToken();
        if (tokenType == WikipediaTokenizerImpl.YYEOF)
        {
            return false;
        }

        string type = WikipediaTokenizerImpl.TOKEN_TYPES[tokenType];
        if (tokenOutput == TOKENS_ONLY || untokenizedTypes.Contains(type) == false)
        {
            SetupToken();
        }
        else if (tokenOutput == UNTOKENIZED_ONLY && untokenizedTypes.Contains(type) == true)
        {
            CollapseTokens(tokenType);
        }
        else if (tokenOutput == BOTH)
        {
            // collapse into a single token, add it to tokens AND output the individual tokens
            // output the untokenized Token first
            CollapseAndSaveTokens(tokenType, type);
        }

        int posinc = scanner.GetPositionIncrement();
        if (first && posinc == 0)
        {
            // don't emit posinc=0 for the first token!
            posinc = 1;
        }

        posIncrAtt.SetPositionIncrement(posinc);
        typeAtt.SetType(type);
        first = false;
        return true;
    }

    private void CollapseAndSaveTokens(int tokenType, string type)
    {
        // collapse
        StringBuilder buffer = new StringBuilder(32);
        int numAdded = scanner.SetText(buffer);
        // TODO: how to know how much whitespace to add
        int theStart = scanner.Yychar();
        int lastPos = theStart + numAdded;
        int tmpTokType;
        int numSeen = 0;
        IList<AttributeSource.State> tmp = new List<AttributeSource.State>();
        SetupSavedToken(0, type);
        tmp.Add(CaptureState());
        // while we can get a token and that token is the same type and we have not transitioned to a
        // new wiki-item of the same type
        while ((tmpTokType = scanner.GetNextToken()) != WikipediaTokenizerImpl.YYEOF && tmpTokType == tokenType && scanner.GetNumWikiTokensSeen() > numSeen)
        {
            int currPos = scanner.Yychar();
            // append whitespace
            for (int i = 0; i < (currPos - lastPos); i++)
            {
                buffer.Append(' ');
            }

            numAdded = scanner.SetText(buffer);
            SetupSavedToken(scanner.GetPositionIncrement(), type);
            tmp.Add(CaptureState());
            numSeen++;
            lastPos = currPos + numAdded;
        }

        // trim the buffer
        // TODO: this is inefficient
        string s = buffer.ToString().Trim();
        termAtt.SetEmpty().Append(s);
        offsetAtt.SetOffset(CorrectOffset(theStart), CorrectOffset(theStart + s.Length));
        flagsAtt.SetFlags(UNTOKENIZED_TOKEN_FLAG);
        // The way the loop is written, we will have proceeded to the next token.  We need to pushback
        // the scanner to lastPos
        if (tmpTokType != WikipediaTokenizerImpl.YYEOF)
        {
            scanner.Yypushback(scanner.Yylength());
        }

        tokens = tmp.GetEnumerator();
    }

    private void SetupSavedToken(int positionInc, string type)
    {
        SetupToken();
        posIncrAtt.SetPositionIncrement(positionInc);
        typeAtt.SetType(type);
    }

    private void CollapseTokens(int tokenType)
    {
        // collapse
        StringBuilder buffer = new StringBuilder(32);
        int numAdded = scanner.SetText(buffer);
        // TODO: how to know how much whitespace to add
        int theStart = scanner.Yychar();
        int lastPos = theStart + numAdded;
        int tmpTokType;
        int numSeen = 0;
        // while we can get a token and that token is the same type and we have not transitioned to a
        // new wiki-item of the same type
        while ((tmpTokType = scanner.GetNextToken()) != WikipediaTokenizerImpl.YYEOF && tmpTokType == tokenType && scanner.GetNumWikiTokensSeen() > numSeen)
        {
            int currPos = scanner.Yychar();
            // append whitespace
            for (int i = 0; i < (currPos - lastPos); i++)
            {
                buffer.Append(' ');
            }

            numAdded = scanner.SetText(buffer);
            numSeen++;
            lastPos = currPos + numAdded;
        }

        // trim the buffer
        // TODO: this is inefficient
        string s = buffer.ToString().Trim();
        termAtt.SetEmpty().Append(s);
        offsetAtt.SetOffset(CorrectOffset(theStart), CorrectOffset(theStart + s.Length));
        flagsAtt.SetFlags(UNTOKENIZED_TOKEN_FLAG);
        // The way the loop is written, we will have proceeded to the next token.  We need to pushback
        // the scanner to lastPos
        if (tmpTokType != WikipediaTokenizerImpl.YYEOF)
        {
            scanner.Yypushback(scanner.Yylength());
        }
        else
        {
            tokens = null;
        }
    }

    private void SetupToken()
    {
        scanner.GetText(termAtt);
        int start = scanner.Yychar();
        offsetAtt.SetOffset(CorrectOffset(start), CorrectOffset(start + termAtt.Length));
    }

    public override void Dispose()
    {
        base.Dispose();
        scanner.Yyreset(input);
    }

    /*
     * (non-Javadoc)
     *
     * @see org.apache.lucene.analysis.TokenStream#reset()
     */
    public override void Reset()
    {
        base.Reset();
        scanner.Yyreset(input);
        tokens = null;
        scanner.Reset();
        first = true;
    }

    public override void End()
    {
        base.End();
        // set final offset
        int finalOffset = CorrectOffset(scanner.Yychar() + scanner.Yylength());
        this.offsetAtt.SetOffset(finalOffset, finalOffset);
    }
}
