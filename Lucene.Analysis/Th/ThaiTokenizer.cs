using Lucene.Analysis.TokenAttributes;
using Lucene.Analysis.Util;
using Lucene.Util;

namespace Lucene.Analysis.Th;

/// <summary>
/// <para>
/// Tokenizer that uses <see cref="BreakIterator"/> to tokenize Thai text.
/// </para>
/// <para>
/// Supports an optional user dictionary (<see cref="Lucene.Analysis.CharArraySet"/>) for custom or domain-specific
/// words. When a user dictionary word matches, it takes precedence over default segmentation
/// boundaries.
/// </para>
/// <para>
/// WARNING: this tokenizer may not be supported by all JREs. It is known to work with Sun/Oracle
/// and Harmony JREs. If your application needs to be fully portable, consider using ICUTokenizer
/// instead, which uses an ICU Thai BreakIterator that will always be available.
/// </para>
/// </summary>
public class ThaiTokenizer : SegmentingTokenizerBase
{
    /// <summary>
    /// True if the JRE supports a working dictionary-based breakiterator for Thai. If this is false,
    /// this tokenizer will not work at all!
    /// </summary>
    public static readonly bool DBBI_AVAILABLE;
    private static readonly BreakIterator proto = BreakIterator.GetWordInstance(new Locale.Builder().SetLanguageTag("th").Build());
    /// <summary>
    /// Creates a new ThaiTokenizer
    /// </summary>
    static ThaiTokenizer()
    {
        // check that we have a working dictionary-based break iterator for thai
        proto.SetText("ภาษาไทย");
        DBBI_AVAILABLE = proto.IsBoundary(4);
    }

    /// <summary>
    /// used for breaking the text into sentences
    /// </summary>
    private static readonly BreakIterator sentenceProto = BreakIterator.GetSentenceInstance(Locale.ROOT);
    /// <summary>
    /// Default buffer size in characters for Thai sentence segmentation
    /// </summary>
    public static readonly int DEFAULT_BUFFER_SIZE = BUFFERMAX;
    private readonly BreakIterator wordBreaker;
    private readonly CharArrayIterator wrapper = CharArrayIterator.NewWordInstance();
    private readonly CharArraySet userDictionary;
    private readonly int minDictWordLen;
    private readonly int maxDictWordLen;
    internal int sentenceStart;
    internal int sentenceEnd;
    private readonly ICharTermAttribute termAtt;
    private readonly IOffsetAttribute offsetAtt;
    /// <summary>
    /// Creates a new ThaiTokenizer
    /// </summary>
    public ThaiTokenizer() : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, null)
    {
    }

    /// <summary>
    /// Creates a new ThaiTokenizer with a user dictionary.
    /// </summary>
    /// <param name="userDictionary">custom dictionary of words, or null for default dictionary only</param>
    public ThaiTokenizer(CharArraySet userDictionary) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, userDictionary)
    {
    }

    /// <summary>
    /// Creates a new ThaiTokenizer with a custom buffer size.
    /// </summary>
    /// <param name="bufferSize">internal buffer size in characters</param>
    public ThaiTokenizer(int bufferSize) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, null, bufferSize)
    {
    }

    /// <summary>
    /// Creates a new ThaiTokenizer with a user dictionary and custom buffer size.
    /// </summary>
    /// <param name="userDictionary">custom dictionary of words, or null for default dictionary only</param>
    /// <param name="bufferSize">internal buffer size in characters</param>
    public ThaiTokenizer(CharArraySet userDictionary, int bufferSize) : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY, userDictionary, bufferSize)
    {
    }

    /// <summary>
    /// Creates a new ThaiTokenizer, supplying the AttributeFactory
    /// </summary>
    public ThaiTokenizer(AttributeFactory factory) : this(factory, null)
    {
    }

    /// <summary>
    /// Creates a new ThaiTokenizer, supplying the AttributeFactory and user dictionary.
    /// </summary>
    /// <param name="factory">AttributeFactory to use</param>
    /// <param name="userDictionary">custom dictionary of words, or null for default dictionary only</param>
    public ThaiTokenizer(AttributeFactory factory, CharArraySet userDictionary) : this(factory, userDictionary, BUFFERMAX)
    {
    }

    /// <summary>
    /// Creates a new ThaiTokenizer, supplying the AttributeFactory, user dictionary, and buffer size.
    /// </summary>
    /// <param name="factory">AttributeFactory to use</param>
    /// <param name="userDictionary">custom dictionary of words, or null for default dictionary only</param>
    /// <param name="bufferSize">internal buffer size in characters</param>
    public ThaiTokenizer(AttributeFactory factory, CharArraySet userDictionary, int bufferSize) : base(factory, (BreakIterator)sentenceProto.Clone(), bufferSize)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        if (!DBBI_AVAILABLE)
        {
            throw new NotSupportedException("This JRE does not have support for Thai segmentation");
        }

        wordBreaker = (BreakIterator)proto.Clone();
        this.userDictionary = userDictionary;
        if (userDictionary != null && !userDictionary.IsEmpty())
        {
            int minLen = int.MaxValue;
            int maxLen = 0;
            foreach (object obj in userDictionary)
            {
                int length = ((char[])obj).Length;
                minLen = Math.Min(minLen, length);
                maxLen = Math.Max(maxLen, length);
            }
            this.minDictWordLen = Math.Max(1, minLen); // ignore empty string
            this.maxDictWordLen = maxLen;
        }
        else
        {
            this.minDictWordLen = 0;
            this.maxDictWordLen = 0;
        }
    }

    protected override bool IsSafeEnd(char ch)
    {
        return base.IsSafeEnd(ch) || Character.IsWhiteSpace(ch);
    }

    protected override void SetNextSentence(int sentenceStart, int sentenceEnd)
    {
        this.sentenceStart = sentenceStart;
        this.sentenceEnd = sentenceEnd;
        wrapper.SetText(buffer, sentenceStart, sentenceEnd - sentenceStart);
        wordBreaker.SetText(wrapper);
    }

    protected override bool IncrementWord()
    {
        int start = wordBreaker.Current();
        if (start == BreakIterator.DONE)
        {
            // BreakIterator exhausted
            return false;
        }

        // find the next set of boundaries, skipping over non-tokens
        int end = wordBreaker.Next();
        while (end != BreakIterator.DONE && !Character.IsLetterOrDigit(Character.CodePointAt(buffer, sentenceStart + start, sentenceEnd)))
        {
            start = end;
            end = wordBreaker.Next();
        }

        if (end == BreakIterator.DONE)
        {
            // BreakIterator exhausted
            return false;
        }

        bool reanchor = false;
        if (userDictionary != null && !userDictionary.IsEmpty())
        {
            int remaining = sentenceEnd - (sentenceStart + start);
            int maxLen = Math.Min(maxDictWordLen, remaining);
            if (Asserts.Enabled && !(minDictWordLen > 0))
                throw new InvalidOperationException("minDictWordLen>0");
            for (int l = maxLen; l >= minDictWordLen; l--)
            {
                if (userDictionary.Contains(buffer, sentenceStart + start, l))
                {
                    int customEnd = start + l;
                    if (customEnd != end)
                    {
                        end = customEnd;
                        if (end >= sentenceEnd - sentenceStart)
                        {
                            wordBreaker.Last();
                        }
                        else if (wordBreaker.IsBoundary(end))
                        {
                            wordBreaker.Following(end - 1);
                        }
                        else
                        {
                            reanchor = true;
                        }
                    }
                    break;
                }
            }
        }

        ClearAttributes();
        termAtt.CopyBuffer(buffer, sentenceStart + start, end - start);
        offsetAtt.SetOffset(CorrectOffset(offset + sentenceStart + start), CorrectOffset(offset + sentenceStart + end));

        if (reanchor)
        {
            sentenceStart += end;
            wrapper.SetText(buffer, sentenceStart, sentenceEnd - sentenceStart);
            wordBreaker.SetText(wrapper);
        }

        return true;
    }
}
