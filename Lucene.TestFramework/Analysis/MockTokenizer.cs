using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Automaton;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Tests.Analysis;
public class MockTokenizer : Tokenizer
{
    /// <summary>
    /// Acts Similar to WhitespaceTokenizer
    /// </summary>
    public static readonly CharacterRunAutomaton WHITESPACE = new CharacterRunAutomaton(Operations.Determinize(new RegExp("[^ \t\r\n]+").ToAutomaton(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT));
    /// <summary>
    /// Acts Similar to KeywordTokenizer. TODO: Keyword returns an "empty" token for an empty reader...
    /// </summary>
    public static readonly CharacterRunAutomaton KEYWORD = new CharacterRunAutomaton(Operations.Determinize(new RegExp(".*").ToAutomaton(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT));
    /// <summary>
    /// Acts like LetterTokenizer.
    /// </summary>
     // the ugly regex below is incomplete Unicode 5.2 [:Letter:]
    public static readonly CharacterRunAutomaton SIMPLE = new CharacterRunAutomaton(Operations.Determinize(new RegExp("[A-Za-zªµºÀ-ÖØ-öø-ˁ一-鿌]+").ToAutomaton(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT));
    /// <summary>
    /// Limit the default token length to a size that doesn't cause random analyzer failures on
    /// unpredictable data like the enwiki data set.
    /// 
    /// <p>This value defaults to {@code CharTokenizer.DEFAULT_MAX_WORD_LEN} (255).
    /// </summary>
    /// <remarks>@see"https://issues.apache.org/jira/browse/LUCENE-10541"</remarks>
    public static readonly int DEFAULT_MAX_TOKEN_LENGTH = 255;
    private readonly CharacterRunAutomaton runAutomaton;
    private readonly bool lowerCase;
    private readonly int maxTokenLength;
    private int state;
    private readonly CharTermAttribute termAtt;
    private readonly OffsetAttribute offsetAtt;
    internal int off = 0;
    // buffered state (previous codepoint and offset). we replay this once we
    // hit a reject state in case it's permissible as the start of a new term.
    // -1 indicates empty buffer
    internal int bufferedCodePoint = -1;
    internal int bufferedOff = -1;
    // TODO: "register" with LuceneTestCase to ensure all streams are closed() ?
    // currently, we can only check that the lifecycle is correct if someone is reusing,
    // but not for "one-offs".
    private enum State
    {
        // consumer set a reader input either via ctor or via reset(Reader)
        SETREADER,
        // consumer has called reset()
        RESET,
        // consumer is consuming, has called incrementToken() == true
        INCREMENT,
        // consumer has called incrementToken() which returned false
        INCREMENT_FALSE,
        // consumer has called end() to perform end of stream operations
        END,
        // consumer has called close() to release any resources
        CLOSE
    }

    private State streamState = State.CLOSE;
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
        this.termAtt = AddAttribute<CharTermAttribute>();
        this.offsetAtt = AddAttribute<OffsetAttribute>();
    }

    public MockTokenizer(CharacterRunAutomaton runAutomaton, bool lowerCase, int maxTokenLength) : this(BaseTokenStreamTestCase.NewAttributeFactory(), runAutomaton, lowerCase, maxTokenLength)
    {
    }

    public MockTokenizer(CharacterRunAutomaton runAutomaton, bool lowerCase) : this(runAutomaton, lowerCase, DEFAULT_MAX_TOKEN_LENGTH)
    {
    }

    /// <summary>
    /// Calls {@link #MockTokenizer(CharacterRunAutomaton, boolean) MockTokenizer(Reader, WHITESPACE,
    /// true)}
    /// </summary>
    public MockTokenizer() : this(WHITESPACE, true)
    {
    }

    public MockTokenizer(AttributeFactory factory, CharacterRunAutomaton runAutomaton, bool lowerCase) : this(factory, runAutomaton, lowerCase, DEFAULT_MAX_TOKEN_LENGTH)
    {
    }

    /// <summary>
    /// Calls {@link #MockTokenizer(AttributeFactory,CharacterRunAutomaton,boolean)
    /// MockTokenizer(AttributeFactory, Reader, WHITESPACE, true)}
    /// </summary>
    public MockTokenizer(AttributeFactory factory) : this(factory, WHITESPACE, true)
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
        if (streamState != State.RESET && streamState != State.INCREMENT)
        {
            Fail("incrementToken() called while in wrong state: " + streamState);
        }

        ClearAttributes();
        for (;;)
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
                    streamState = State.INCREMENT;
                    return true;
                }
            }
        }

        streamState = State.INCREMENT_FALSE;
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
            if (Char.IsLowSurrogate((char)(ch)))
            {
                FailAlways("unpaired low surrogate: " + Integer.ToHexString(ch));
            }

            off++;
            if (Char.IsHighSurrogate((char)(ch)))
            {
                int ch2 = ReadChar();
                if (ch2 >= 0)
                {
                    off++;
                    if (!Char.IsLowSurrogate((char)(ch2)))
                    {
                        FailAlways("unpaired high surrogate: " + Integer.ToHexString(ch) + ", followed by: " + Integer.ToHexString(ch2));
                    }

                    return Character.ToCodePoint((char)(ch), (char)(ch2));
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
                break;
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
            if (streamState == State.RESET)
            {
                Fail("double reset()");
            }
        }
        finally
        {
            streamState = State.RESET;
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
            if (!(streamState == State.END || streamState == State.CLOSE))
            {
                Fail("close() called in wrong state: " + streamState);
            }
        }
        finally
        {
            streamState = State.CLOSE;
        }
    }

    protected override void SetReaderTestPoint()
    {
        try
        {
            if (streamState != State.CLOSE)
            {
                Fail("setReader() called in wrong state: " + streamState);
            }
        }
        finally
        {
            streamState = State.SETREADER;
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
            if (streamState != State.INCREMENT_FALSE)
            {
                Fail("end() called in wrong state=" + streamState + "!");
            }
        }
        finally
        {
            streamState = State.END;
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