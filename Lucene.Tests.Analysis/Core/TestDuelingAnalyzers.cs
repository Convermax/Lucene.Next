using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Core;
public class TestDuelingAnalyzers : BaseTokenStreamTestCase
{
    private static CharacterRunAutomaton jvmLetter;
    public TestDuelingAnalyzers()
    {
        Lucene.Util.Automaton.Automaton single = new Lucene.Util.Automaton.Automaton();
        int initial = single.CreateState();
        int accept = single.CreateState();
        single.SetAccept(accept, true);
        // build an automaton matching this jvm's letter definition
        for (int i = 0; i <= 0x10FFFF; i++)
        {
            if (Character.IsLetter(i))
            {
                single.AddTransition(initial, accept, i);
            }
        }

        Lucene.Util.Automaton.Automaton repeat = Operations.Repeat(single);
        jvmLetter = new CharacterRunAutomaton(repeat);
    }

    public override void Dispose()
    {
        base.Dispose();
        jvmLetter = null;
    }

    public virtual void TestLetterAscii()
    {
        Random random = Random();
        Analyzer left = new MockAnalyzer(random, jvmLetter, false);
        Analyzer right = new AnonymousAnalyzer();
        for (int i = 0; i < 200; i++)
        {
            string s = TestUtil.RandomSimpleString(random);
            AssertEquals(s, left.TokenStream("foo", NewStringReader(s)), right.TokenStream("foo", NewStringReader(s)));
        }

        IOUtils.Dispose(left, right);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new LetterTokenizer(NewAttributeFactory());
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    // not so useful since it's all one token?!
    public virtual void TestLetterAsciiHuge()
    {
        Random random = Random();
        // CharTokenizer.IO_BUFFER_SIZE*2
        int maxLength = 8192;
        MockAnalyzer left = new MockAnalyzer(random, jvmLetter, false);
        // match CharTokenizer's max token length
        left.SetMaxTokenLength(255);
        Analyzer right = new AnonymousAnalyzer1();
        int numIterations = AtLeast(10);
        for (int i = 0; i < numIterations; i++)
        {
            string s = TestUtil.RandomSimpleString(random, maxLength);
            AssertEquals(s, left.TokenStream("foo", NewStringReader(s)), right.TokenStream("foo", NewStringReader(s)));
        }

        IOUtils.Dispose(left, right);
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new LetterTokenizer(NewAttributeFactory());
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    public virtual void TestLetterHtmlish()
    {
        Random random = Random();
        Analyzer left = new MockAnalyzer(random, jvmLetter, false);
        Analyzer right = new AnonymousAnalyzer2();
        for (int i = 0; i < 200; i++)
        {
            string s = TestUtil.RandomHtmlishString(random, 20);
            AssertEquals(s, left.TokenStream("foo", NewStringReader(s)), right.TokenStream("foo", NewStringReader(s)));
        }

        IOUtils.Dispose(left, right);
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new LetterTokenizer(NewAttributeFactory());
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    public virtual void TestLetterHtmlishHuge()
    {
        Random random = Random();
        // this is number of elements, not chars!
        int maxLength = 1024;
        MockAnalyzer left = new MockAnalyzer(random, jvmLetter, false);
        // match CharTokenizer's max token length
        left.SetMaxTokenLength(255);
        Analyzer right = new AnonymousAnalyzer3();
        int numIterations = AtLeast(10);
        for (int i = 0; i < numIterations; i++)
        {
            string s = TestUtil.RandomHtmlishString(random, maxLength);
            AssertEquals(s, left.TokenStream("foo", NewStringReader(s)), right.TokenStream("foo", NewStringReader(s)));
        }

        IOUtils.Dispose(left, right);
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new LetterTokenizer(NewAttributeFactory());
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    public virtual void TestLetterUnicode()
    {
        Random random = Random();
        Analyzer left = new MockAnalyzer(Random(), jvmLetter, false);
        Analyzer right = new AnonymousAnalyzer4();
        for (int i = 0; i < 200; i++)
        {
            string s = TestUtil.RandomUnicodeString(random);
            AssertEquals(s, left.TokenStream("foo", NewStringReader(s)), right.TokenStream("foo", NewStringReader(s)));
        }

        IOUtils.Dispose(left, right);
    }

    private sealed class AnonymousAnalyzer4 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new LetterTokenizer(NewAttributeFactory());
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    public virtual void TestLetterUnicodeHuge()
    {
        Random random = Random();
        // CharTokenizer.IO_BUFFER_SIZE + fudge
        int maxLength = 4300;
        MockAnalyzer left = new MockAnalyzer(random, jvmLetter, false);
        // match CharTokenizer's max token length
        left.SetMaxTokenLength(255);
        Analyzer right = new AnonymousAnalyzer5();
        int numIterations = AtLeast(10);
        for (int i = 0; i < numIterations; i++)
        {
            string s = TestUtil.RandomUnicodeString(random, maxLength);
            AssertEquals(s, left.TokenStream("foo", NewStringReader(s)), right.TokenStream("foo", NewStringReader(s)));
        }

        IOUtils.Dispose(left, right);
    }

    private sealed class AnonymousAnalyzer5 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new LetterTokenizer(NewAttributeFactory());
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    // we only check a few core attributes here.
    // TODO: test other things
    public virtual void AssertEquals(string s, TokenStream left, TokenStream right)
    {
        left.Reset();
        right.Reset();
        CharTermAttribute leftTerm = left.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        CharTermAttribute rightTerm = right.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        OffsetAttribute leftOffset = left.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        OffsetAttribute rightOffset = right.AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        PositionIncrementAttribute leftPos = left.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        PositionIncrementAttribute rightPos = right.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        while (left.IncrementToken())
        {
            AssertTrue("wrong number of tokens for input: " + s, right.IncrementToken());
            AssertEquals("wrong term text for input: " + s, leftTerm.ToString(), rightTerm.ToString());
            AssertEquals("wrong position for input: " + s, leftPos.GetPositionIncrement(), rightPos.GetPositionIncrement());
            AssertEquals("wrong start offset for input: " + s, leftOffset.StartOffset(), rightOffset.StartOffset());
            AssertEquals("wrong end offset for input: " + s, leftOffset.EndOffset(), rightOffset.EndOffset());
        }

        AssertFalse("wrong number of tokens for input: " + s, right.IncrementToken());
        left.End();
        right.End();
        AssertEquals("wrong final offset for input: " + s, leftOffset.EndOffset(), rightOffset.EndOffset());
        left.Dispose();
        right.Dispose();
    }

    // TODO: maybe push this out to _TestUtil or LuceneTestCase and always use it instead?
    private static System.IO.TextReader NewStringReader(string s)
    {
        Random random = Random();
        System.IO.TextReader r = new System.IO.StringReader(s);
        if (random.NextBoolean())
        {
            r = new MockReaderWrapper(random, r);
        }

        return r;
    }
}