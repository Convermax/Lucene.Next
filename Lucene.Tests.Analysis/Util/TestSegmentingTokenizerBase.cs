using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Util;
public class TestSegmentingTokenizerBase : BaseTokenStreamTestCase
{
    private Analyzer sentence, sentenceAndWord;
    public override void SetUp()
    {
        base.SetUp();
        sentence = new AnonymousAnalyzer();
        sentenceAndWord = new AnonymousAnalyzer1();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new WholeSentenceTokenizer());
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new SentenceAndWordTokenizer());
        }
    }

    public override void Dispose()
    {
        IOUtils.Dispose(sentence, sentenceAndWord);
        base.Dispose();
    }

    /// <summary>
    /// Some simple examples, just outputting the whole sentence boundaries as "terms"
    /// </summary>
    public virtual void TestBasics()
    {
        AssertAnalyzesTo(sentence, "The acronym for United States is U.S. but this doesn't end a sentence", new string[] { "The acronym for United States is U.S. but this doesn't end a sentence" });
        AssertAnalyzesTo(sentence, "He said, \"Are you going?\" John shook his head.", new string[] { "He said, \"Are you going?\" ", "John shook his head." });
    }

    /// <summary>
    /// Test a subclass that sets some custom attribute values
    /// </summary>
    public virtual void TestCustomAttributes()
    {
        AssertAnalyzesTo(sentenceAndWord, "He said, \"Are you going?\" John shook his head.", new string[] { "He", "said", "Are", "you", "going", "John", "shook", "his", "head" }, new int[] { 0, 3, 10, 14, 18, 26, 31, 37, 41 }, new int[] { 2, 7, 13, 17, 23, 30, 36, 40, 45 }, new int[] { 1, 1, 1, 1, 1, 2, 1, 1, 1 });
    }

    /// <summary>
    /// Tests tokenstream reuse
    /// </summary>
    public virtual void TestReuse()
    {
        AssertAnalyzesTo(sentenceAndWord, "He said, \"Are you going?\"", new string[] { "He", "said", "Are", "you", "going" }, new int[] { 0, 3, 10, 14, 18 }, new int[] { 2, 7, 13, 17, 23 }, new int[] { 1, 1, 1, 1, 1 });
        AssertAnalyzesTo(sentenceAndWord, "John shook his head.", new string[] { "John", "shook", "his", "head" }, new int[] { 0, 5, 11, 15 }, new int[] { 4, 10, 14, 19 }, new int[] { 1, 1, 1, 1 });
    }

    /// <summary>
    /// Tests TokenStream.end()
    /// </summary>
    public virtual void TestEnd()
    {
        // BaseTokenStreamTestCase asserts that end() is set to our StringReader's length for us here.
        // we add some junk whitespace to the end just to test it.
        AssertAnalyzesTo(sentenceAndWord, "John shook his head          ", new string[] { "John", "shook", "his", "head" });
        AssertAnalyzesTo(sentenceAndWord, "John shook his head.          ", new string[] { "John", "shook", "his", "head" });
    }

    /// <summary>
    /// Tests terms which span across boundaries
    /// </summary>
    public virtual void TestHugeDoc()
    {
        StringBuilder sb = new StringBuilder();
        char[] whitespace = new char[4094];
        DummyArrays.Fill(whitespace, '\n');
        sb.Append(whitespace);
        sb.Append("testing 1234");
        string input = sb.ToString();
        AssertAnalyzesTo(sentenceAndWord, input, new string[] { "testing", "1234" });
    }

    /// <summary>
    /// Tests the handling of binary/malformed data
    /// </summary>
    public virtual void TestHugeTerm()
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < 10240; i++)
        {
            sb.Append('a');
        }

        string input = sb.ToString();
        char[] token = new char[1024];
        DummyArrays.Fill(token, 'a');
        string expectedToken = new string (token);
        string[] expected = new[]
        {
            expectedToken,
            expectedToken,
            expectedToken,
            expectedToken,
            expectedToken,
            expectedToken,
            expectedToken,
            expectedToken,
            expectedToken,
            expectedToken
        };
        AssertAnalyzesTo(sentence, input, expected);
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CheckRandomData(Random(), sentence, 200 * RANDOM_MULTIPLIER);
        CheckRandomData(Random(), sentenceAndWord, 200 * RANDOM_MULTIPLIER);
    }

    /// <summary>
    /// Test customizable buffer size with tiny buffer
    /// </summary>
    public virtual void TestCustomBufferSize()
    {
        Analyzer a = new AnonymousAnalyzer2();
        AssertAnalyzesTo(a, "Sentence one.\nSentence two.", new string[] { "Sentence one.\n", "Sentence two." });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new WholeSentenceTokenizer(16));
        }
    }

    // some tokenizers for testing
    /// <summary>
    /// silly tokenizer that just returns whole sentences as tokens
    /// </summary>
    internal class WholeSentenceTokenizer : SegmentingTokenizerBase
    {
        internal int sentenceStart, sentenceEnd;
        internal bool hasSentence;
        private CharTermAttribute termAtt;
        private OffsetAttribute offsetAtt;
        public WholeSentenceTokenizer() : this(BUFFERMAX)
        {
        }

        public WholeSentenceTokenizer(int bufferSize) : base(NewAttributeFactory(), BreakIterator.GetSentenceInstance(Locale.ROOT), bufferSize)
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        }

        protected override void SetNextSentence(int sentenceStart, int sentenceEnd)
        {
            this.sentenceStart = sentenceStart;
            this.sentenceEnd = sentenceEnd;
            hasSentence = true;
        }

        protected override bool IncrementWord()
        {
            if (hasSentence)
            {
                hasSentence = false;
                ClearAttributes();
                termAtt.CopyBuffer(buffer, sentenceStart, sentenceEnd - sentenceStart);
                offsetAtt.SetOffset(CorrectOffset(offset + sentenceStart), CorrectOffset(offset + sentenceEnd));
                return true;
            }
            else
            {
                return false;
            }
        }
    }

    /// <summary>
    /// simple tokenizer, that bumps posinc + 1 for tokens after a sentence boundary to inhibit phrase
    /// queries without slop.
    /// </summary>
    internal class SentenceAndWordTokenizer : SegmentingTokenizerBase
    {
        internal int sentenceStart, sentenceEnd;
        internal int wordStart, wordEnd;
        internal int posBoost = -1; // initially set to -1 so the first word in the document doesn't get a pos boost
        private CharTermAttribute termAtt;
        private OffsetAttribute offsetAtt;
        private PositionIncrementAttribute posIncAtt;
        public SentenceAndWordTokenizer() : base(NewAttributeFactory(), BreakIterator.GetSentenceInstance(Locale.ROOT))
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
            posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        }

        protected override void SetNextSentence(int sentenceStart, int sentenceEnd)
        {
            this.wordStart = this.wordEnd = this.sentenceStart = sentenceStart;
            this.sentenceEnd = sentenceEnd;
            posBoost++;
        }

        public override void Reset()
        {
            base.Reset();
            posBoost = -1;
        }

        protected override bool IncrementWord()
        {
            wordStart = wordEnd;
            while (wordStart < sentenceEnd)
            {
                if (Character.IsLetterOrDigit(buffer[wordStart]))
                    break;
                wordStart++;
            }

            if (wordStart == sentenceEnd)
                return false;
            wordEnd = wordStart + 1;
            while (wordEnd < sentenceEnd && Character.IsLetterOrDigit(buffer[wordEnd]))
                wordEnd++;
            ClearAttributes();
            termAtt.CopyBuffer(buffer, wordStart, wordEnd - wordStart);
            offsetAtt.SetOffset(CorrectOffset(offset + wordStart), CorrectOffset(offset + wordEnd));
            posIncAtt.SetPositionIncrement(posIncAtt.GetPositionIncrement() + posBoost);
            posBoost = 0;
            return true;
        }
    }
}