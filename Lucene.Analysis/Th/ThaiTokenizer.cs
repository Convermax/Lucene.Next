using Lucene.Analysis.Tokenattributes;
using Lucene.Analysis.Util;
using Lucene.Util;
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

namespace Lucene.Analysis.Th;
public class ThaiTokenizer : SegmentingTokenizerBase
{
    /// <summary>
    /// True if the JRE supports a working dictionary-based breakiterator for Thai. If this is false,
    /// this tokenizer will not work at all!
    /// </summary>
    public static readonly bool DBBI_AVAILABLE;
    private static readonly BreakIterator proto = BreakIterator.GetWordInstance(new Locale.Builder().SetLanguageTag("th").Build());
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
    private readonly BreakIterator wordBreaker;
    private readonly CharArrayIterator wrapper = CharArrayIterator.NewWordInstance();
    internal int sentenceStart;
    internal int sentenceEnd;
    private readonly CharTermAttribute termAtt;
    private readonly OffsetAttribute offsetAtt;
    /// <summary>
    /// Creates a new ThaiTokenizer
    /// </summary>
    public ThaiTokenizer() : this(DEFAULT_TOKEN_ATTRIBUTE_FACTORY)
    {
    }

    /// <summary>
    /// Creates a new ThaiTokenizer, supplying the AttributeFactory
    /// </summary>
    public ThaiTokenizer(AttributeFactory factory) : base(factory, (BreakIterator)(sentenceProto.Clone()))
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));   
        if (!DBBI_AVAILABLE)
        {
            throw new NotSupportedException("This JRE does not have support for Thai segmentation");
        }

        wordBreaker = (BreakIterator)(proto.Clone());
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

        ClearAttributes();
        termAtt.CopyBuffer(buffer, sentenceStart + start, end - start);
        offsetAtt.SetOffset(CorrectOffset(offset + sentenceStart + start), CorrectOffset(offset + sentenceStart + end));
        return true;
    }
}