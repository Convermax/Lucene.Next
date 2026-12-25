using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Tests.Analysis;

public class MockTokenizer : Tokenizer
{
    /// <summary>
    /// Acts Similar to WhitespaceTokenizer
    /// </summary>
    public static readonly CharacterRunAutomaton Whitespace = new CharacterRunAutomaton(Operations.Determinize(new RegExp("[^ \t\r\n]+").ToAutomaton(), Operations.DefaultDeterminizeWorkLimit));
    /// <summary>
    /// Acts Similar to KeywordTokenizer. TODO: Keyword returns an "empty" token for an empty reader...
    /// </summary>
    public static readonly CharacterRunAutomaton Keyword = new CharacterRunAutomaton(Operations.Determinize(new RegExp(".*").ToAutomaton(), Operations.DefaultDeterminizeWorkLimit));
    /// <summary>
    /// Acts like LetterTokenizer.
    /// </summary>
     // the ugly regex below is incomplete Unicode 5.2 [:Letter:]
    public static readonly CharacterRunAutomaton Simple = new CharacterRunAutomaton(Operations.Determinize(new RegExp("[A-Za-zªµºÀ-ÖØ-öø-ˁ一-鿌]+").ToAutomaton(), Operations.DefaultDeterminizeWorkLimit));
    /// <summary>
    /// Limit the default token length to a size that doesn't cause random analyzer failures on
    /// unpredictable data like the enwiki data set.
    ///
    /// <p>This value defaults to {@code CharTokenizer.DefaultMaxWordLen} (255).
    /// </summary>
    /// <remarks>@see"https://issues.apache.org/jira/browse/LUCENE-10541"</remarks>
    public static readonly int DefaultMaxTokenLength = 255;
    private readonly CharacterRunAutomaton runAutomaton;
    private readonly bool lowerCase;
    private readonly int maxTokenLength;
    private int state;
    private readonly ICharTermAttribute termAtt;
    private readonly IOffsetAttribute offsetAtt;
    internal int off = 0;
    // buffered state (previous codepoint and offset). we replay this once we
    // hit a reject state in case it's permissible as the start of a new term.
    // -1 indicates empty buffer
    internal int bufferedCodePoint = -1;
    internal int bufferedOff = -1;
    // TODO: "register" with LuceneTestCase to ensure all streams are closed() ?
    // currently, we can only check that the lifecycle is correct if someone is reusing,
    // but not for "one-offs".
    private new enum State
    {
        // consumer set a reader input either via ctor or via reset(Reader)
        Setreader,
        // consumer has called reset()
        Reset,
        // consumer is consuming, has called incrementToken() == true
        Increment,
        // consumer has called incrementToken() which returned false
        IncrementFalse,
        // consumer has called end() to perform end of stream operations
        End,
        // consumer has called close() to release any resources
        Close
    }

    private State streamState = State.Close;
    // only for checks
    private int lastOffset = 0;
    private bool enableChecks = true;
    // evil: but we don't change the behavior with this random, we only switch up how we read
    private readonly Random random;
    public MockTokenizer(AttributeFactory factory, CharacterRunAutomaton runAutomaton, bool lowerCase, int maxTokenLength) : base(factory)
    {
        this.runAutomaton = runAutomaton;
        this.lowerCase = lowerCase;
        this.state = 0;
        this.maxTokenLength = maxTokenLength;
        this.random = new Random((int)LuceneTestCase.Random().NextLong());
        this.termAtt = AddAttribute<ICharTermAttribute>();
        this.offsetAtt = AddAttribute<IOffsetAttribute>();
    }

    public MockTokenizer(CharacterRunAutomaton runAutomaton, bool lowerCase, int maxTokenLength) : this(BaseTokenStreamTestCase.NewAttributeFactory(), runAutomaton, lowerCase, maxTokenLength)
    {
    }

    public MockTokenizer(CharacterRunAutomaton runAutomaton, bool lowerCase) : this(runAutomaton, lowerCase, DefaultMaxTokenLength)
    {
    }

    /// <summary>
    /// Calls {@link #MockTokenizer(CharacterRunAutomaton, boolean) MockTokenizer(Reader, WHITESPACE,
    /// true)}
    /// </summary>
    public MockTokenizer() : this(Whitespace, true)
    {
    }

    public MockTokenizer(AttributeFactory factory, CharacterRunAutomaton runAutomaton, bool lowerCase) : this(factory, runAutomaton, lowerCase, DefaultMaxTokenLength)
    {
    }

    /// <summary>
    /// Calls {@link #MockTokenizer(AttributeFactory,CharacterRunAutomaton,boolean)
    /// MockTokenizer(AttributeFactory, Reader, WHITESPACE, true)}
    /// </summary>
    public MockTokenizer(AttributeFactory factory) : this(factory, Whitespace, true)
    {
    }

    // we allow some checks (e.g. state machine) to be turned off.
    // turning off checks just means we suppress exceptions from them
    private void Fail(string message)
    {
        if (enableChecks)
        {
            throw new InvalidOperationException(message);
        }
    }

    private void FailAlways(string message)
    {
        throw new InvalidOperationException(message);
    }

    public override bool IncrementToken()
    {
        if (streamState != State.Reset && streamState != State.Increment)
        {
            Fail("incrementToken() called while in wrong state: " + streamState.Name());
        }

        ClearAttributes();
        for (; ; )
        {
            int startOffset;
            int cp;
            if (bufferedCodePoint >= 0)
            {
                cp = bufferedCodePoint;
                startOffset = bufferedOff;
                bufferedCodePoint = -1;
            }
            else
            {
                startOffset = off;
                cp = ReadCodePoint();
            }

            if (cp < 0)
            {
                break;
            }
            else if (IsTokenChar(cp))
            {
                char[] chars = new char[2];
                int endOffset;
                do
                {
                    int len = Character.ToChars(Normalize(cp), chars, 0);
                    for (int i = 0; i < len; i++)
                    {
                        termAtt.Append(chars[i]);
                    }

                    endOffset = off;
                    if (termAtt.Length >= maxTokenLength)
                    {
                        break;
                    }

                    cp = ReadCodePoint();
                }
                while (cp >= 0 && IsTokenChar(cp));
                if (termAtt.Length < maxTokenLength)
                {
                    // buffer up, in case the "rejected" char can start a new word of its own
                    bufferedCodePoint = cp;
                    bufferedOff = endOffset;
                }
                else
                {
                    // otherwise, it's because we hit term limit.
                    bufferedCodePoint = -1;
                }

                int correctedStartOffset = CorrectOffset(startOffset);
                int correctedEndOffset = CorrectOffset(endOffset);
                if (correctedStartOffset < 0)
                {
                    FailAlways("invalid start offset: " + correctedStartOffset + ", before correction: " + startOffset);
                }

                if (correctedEndOffset < 0)
                {
                    FailAlways("invalid end offset: " + correctedEndOffset + ", before correction: " + endOffset);
                }

                if (correctedStartOffset < lastOffset)
                {
                    FailAlways("start offset went backwards: " + correctedStartOffset + ", before correction: " + startOffset + ", lastOffset: " + lastOffset);
                }

                lastOffset = correctedStartOffset;
                if (correctedEndOffset < correctedStartOffset)
                {
                    FailAlways("end offset: " + correctedEndOffset + " is before start offset: " + correctedStartOffset);
                }

                offsetAtt.SetOffset(correctedStartOffset, correctedEndOffset);
                if (state == -1 || runAutomaton.IsAccept(state))
                {
                    // either we hit a reject state (longest match), or end-of-text, but in an accept state
                    streamState = State.Increment;
                    return true;
                }
            }
        }

        streamState = State.IncrementFalse;
        return false;
    }

    protected virtual int ReadCodePoint()
    {
        int ch = ReadChar();
        if (ch < 0)
        {
            return ch;
        }
        else
        {
            if (Char.IsLowSurrogate((char)ch))
            {
                FailAlways("unpaired low surrogate: " + Integer.ToHexString(ch));
            }

            off++;
            if (Char.IsHighSurrogate((char)ch))
            {
                int ch2 = ReadChar();
                if (ch2 >= 0)
                {
                    off++;
                    if (!Char.IsLowSurrogate((char)ch2))
                    {
                        FailAlways("unpaired high surrogate: " + Integer.ToHexString(ch) + ", followed by: " + Integer.ToHexString(ch2));
                    }

                    return Character.ToCodePoint((char)ch, (char)ch2);
                }
                else
                {
                    FailAlways("stream ends with unpaired high surrogate: " + Integer.ToHexString(ch));
                }
            }

            return ch;
        }
    }

    protected virtual int ReadChar()
    {
        switch (random.NextInt(10))
        {
            case 0:
                {
                    // read(char[])
                    char[] c = new char[1];
                    int ret = input.Read(c);
                    return ret <= 0 ? -1 : c[0];
                }

            case 1:
                {
                    // read(char[], int, int)
                    char[] c = new char[2];
                    int ret = input.Read(c, 1, 1);
                    return ret <= 0 ? -1 : c[1];
                }

            //case 2:
            //{
            //    // read(CharBuffer)
            //    char[] c = new char[1];
            //    CharBuffer cb = CharBuffer.Wrap(c);
            //    int ret = input.Read(cb);
            //    return ret < 0 ? ret : c[0];
            //}

            default:
                // read()
                return input.Read();
        }
    }

    protected virtual bool IsTokenChar(int c)
    {
        if (state < 0)
        {
            state = 0;
        }

        state = runAutomaton.Step(state, c);
        if (state < 0)
        {
            return false;
        }
        else
        {
            return true;
        }
    }

    protected virtual int Normalize(int c)
    {
        return lowerCase ? CharUtils.ToLower(c) : c;
    }

    public override void Reset()
    {
        try
        {
            base.Reset();
            state = 0;
            lastOffset = off = 0;
            bufferedCodePoint = -1;
            if (streamState == State.Reset)
            {
                Fail("double reset()");
            }
        }
        finally
        {
            streamState = State.Reset;
        }
    }

    public override void Dispose()
    {
        try
        {
            base.Dispose();
            // in some exceptional cases (e.g. TestIndexWriterExceptions) a test can prematurely close()
            // these tests should disable this check, by default we check the normal workflow.
            // TODO: investigate the CachingTokenFilter "double-close"... for now we ignore this
            if (!(streamState == State.End || streamState == State.Close))
            {
                Fail("close() called in wrong state: " + streamState.Name());
            }
        }
        finally
        {
            streamState = State.Close;
        }
    }

    protected override void SetReaderTestPoint()
    {
        try
        {
            if (streamState != State.Close)
            {
                Fail("setReader() called in wrong state: " + streamState.Name());
            }
        }
        finally
        {
            streamState = State.Setreader;
        }
    }

    public override void End()
    {
        try
        {
            base.End();
            int finalOffset = CorrectOffset(off);
            offsetAtt.SetOffset(finalOffset, finalOffset);
            // some tokenizers, such as limiting tokenizers, call end() before incrementToken() returns
            // false.
            // these tests should disable this check (in general you should consume the entire stream)
            if (streamState != State.IncrementFalse)
            {
                Fail("end() called in wrong state=" + streamState.Name() + "!");
            }
        }
        finally
        {
            streamState = State.End;
        }
    }

    /// <summary>
    /// Toggle consumer workflow checking: if your test consumes tokenstreams normally you should leave
    /// this enabled.
    /// </summary>
    public virtual void SetEnableChecks(bool enableChecks)
    {
        this.enableChecks = enableChecks;
    }
}
