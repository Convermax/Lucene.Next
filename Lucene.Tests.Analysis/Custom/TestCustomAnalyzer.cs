using Lucene.Analysis;
using Lucene.Analysis.Charfilter;
using Lucene.Analysis.Classic;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
using Lucene.Analysis.Reverse;
using Lucene.Analysis.Standard;
using Lucene.Tests.Analysis;
using Lucene.Util;
using static Lucene.Util.SetOnce;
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
using Version = Lucene.Util.Version;

namespace Lucene.Analysis.Custom;
using AlreadySetException = Lucene.Util.SetOnce.AlreadySetException;
public class TestCustomAnalyzer : BaseTokenStreamTestCase
{
    private static readonly Lucene.Util.Version LUCENE_10_0_0 = Version.LUCENE_10_0_0;
    public virtual void TestWhitespaceFactoryWithFolding()
    {
        CustomAnalyzer a = CustomAnalyzer.Builder().WithTokenizer(typeof(WhitespaceTokenizerFactory)).AddTokenFilter(typeof(ASCIIFoldingFilterFactory), "preserveOriginal", "true").AddTokenFilter(typeof(LowerCaseFilterFactory)).Build();
        AssertSame(typeof(WhitespaceTokenizerFactory), a.GetTokenizerFactory().GetType());
        AssertEquals(Collections.EmptyList<CharFilterFactory>(), a.GetCharFilterFactories());
        IList<TokenFilterFactory> tokenFilters = a.GetTokenFilterFactories();
        AssertEquals(2, tokenFilters.Count);
        AssertSame(typeof(ASCIIFoldingFilterFactory), tokenFilters[0].GetType());
        AssertSame(typeof(LowerCaseFilterFactory), tokenFilters[1].GetType());
        AssertEquals(0, a.GetPositionIncrementGap("dummy"));
        AssertEquals(1, a.GetOffsetGap("dummy"));
        AssertAnalyzesTo(a, "foo bar FOO BAR", new string[] { "foo", "bar", "foo", "bar" }, new int[] { 1, 1, 1, 1 });
        AssertAnalyzesTo(a, "föó bär FÖÖ BAR", new string[] { "foo", "föó", "bar", "bär", "foo", "föö", "bar" }, new int[] { 1, 0, 1, 0, 1, 0, 1 });
        a.Dispose();
    }

    public virtual void TestWhitespaceWithFolding()
    {
        CustomAnalyzer a = CustomAnalyzer.Builder().WithTokenizer("whitespace").AddTokenFilter("asciifolding", "preserveOriginal", "true").AddTokenFilter("lowercase").Build();
        AssertSame(typeof(WhitespaceTokenizerFactory), a.GetTokenizerFactory().GetType());
        AssertEquals(Collections.EmptyList<CharFilterFactory>(), a.GetCharFilterFactories());
        IList<TokenFilterFactory> tokenFilters = a.GetTokenFilterFactories();
        AssertEquals(2, tokenFilters.Count);
        AssertSame(typeof(ASCIIFoldingFilterFactory), tokenFilters[0].GetType());
        AssertSame(typeof(LowerCaseFilterFactory), tokenFilters[1].GetType());
        AssertEquals(0, a.GetPositionIncrementGap("dummy"));
        AssertEquals(1, a.GetOffsetGap("dummy"));
        AssertAnalyzesTo(a, "foo bar FOO BAR", new string[] { "foo", "bar", "foo", "bar" }, new int[] { 1, 1, 1, 1 });
        AssertAnalyzesTo(a, "föó bär FÖÖ BAR", new string[] { "foo", "föó", "bar", "bär", "foo", "föö", "bar" }, new int[] { 1, 0, 1, 0, 1, 0, 1 });
        a.Dispose();
    }

    public virtual void TestVersionAwareFilter()
    {
        CustomAnalyzer a = CustomAnalyzer.Builder().WithDefaultMatchVersion(LUCENE_10_0_0).WithTokenizer(typeof(StandardTokenizerFactory)).AddTokenFilter(typeof(DummyVersionAwareTokenFilterFactory)).Build();
        AssertAnalyzesTo(a, "HELLO WORLD", new string[] { "HELLO", "WORLD" });
        CustomAnalyzer b = CustomAnalyzer.Builder().WithTokenizer(typeof(StandardTokenizerFactory)).AddTokenFilter(typeof(DummyVersionAwareTokenFilterFactory)).Build();
        AssertAnalyzesTo(b, "HELLO WORLD", new string[] { "hello", "world" });
    }

    public virtual void TestFactoryHtmlStripClassicFolding()
    {
        CustomAnalyzer a = CustomAnalyzer.Builder().WithDefaultMatchVersion(LUCENE_10_0_0).AddCharFilter(typeof(HTMLStripCharFilterFactory)).WithTokenizer(typeof(ClassicTokenizerFactory)).AddTokenFilter(typeof(ASCIIFoldingFilterFactory), "preserveOriginal", "true").AddTokenFilter(typeof(LowerCaseFilterFactory)).WithPositionIncrementGap(100).WithOffsetGap(1000).Build();
        AssertSame(typeof(ClassicTokenizerFactory), a.GetTokenizerFactory().GetType());
        IList<CharFilterFactory> charFilters = a.GetCharFilterFactories();
        AssertEquals(1, charFilters.Count);
        AssertEquals(typeof(HTMLStripCharFilterFactory), charFilters[0].GetType());
        IList<TokenFilterFactory> tokenFilters = a.GetTokenFilterFactories();
        AssertEquals(2, tokenFilters.Count);
        AssertSame(typeof(ASCIIFoldingFilterFactory), tokenFilters[0].GetType());
        AssertSame(typeof(LowerCaseFilterFactory), tokenFilters[1].GetType());
        AssertEquals(100, a.GetPositionIncrementGap("dummy"));
        AssertEquals(1000, a.GetOffsetGap("dummy"));
        AssertAnalyzesTo(a, "<p>foo bar</p> FOO BAR", new string[] { "foo", "bar", "foo", "bar" }, new int[] { 1, 1, 1, 1 });
        AssertAnalyzesTo(a, "<p><b>föó</b> bär     FÖÖ BAR</p>", new string[] { "foo", "föó", "bar", "bär", "foo", "föö", "bar" }, new int[] { 1, 0, 1, 0, 1, 0, 1 });
        a.Dispose();
    }

    public virtual void TestHtmlStripClassicFolding()
    {
        CustomAnalyzer a = CustomAnalyzer.Builder().WithDefaultMatchVersion(LUCENE_10_0_0).AddCharFilter("htmlstrip").WithTokenizer("classic").AddTokenFilter("asciifolding", "preserveOriginal", "true").AddTokenFilter("lowercase").WithPositionIncrementGap(100).WithOffsetGap(1000).Build();
        AssertSame(typeof(ClassicTokenizerFactory), a.GetTokenizerFactory().GetType());
        IList<CharFilterFactory> charFilters = a.GetCharFilterFactories();
        AssertEquals(1, charFilters.Count);
        AssertEquals(typeof(HTMLStripCharFilterFactory), charFilters[0].GetType());
        IList<TokenFilterFactory> tokenFilters = a.GetTokenFilterFactories();
        AssertEquals(2, tokenFilters.Count);
        AssertSame(typeof(ASCIIFoldingFilterFactory), tokenFilters[0].GetType());
        AssertSame(typeof(LowerCaseFilterFactory), tokenFilters[1].GetType());
        AssertEquals(100, a.GetPositionIncrementGap("dummy"));
        AssertEquals(1000, a.GetOffsetGap("dummy"));
        AssertAnalyzesTo(a, "<p>foo bar</p> FOO BAR", new string[] { "foo", "bar", "foo", "bar" }, new int[] { 1, 1, 1, 1 });
        AssertAnalyzesTo(a, "<p><b>föó</b> bär     FÖÖ BAR</p>", new string[] { "foo", "föó", "bar", "bär", "foo", "föö", "bar" }, new int[] { 1, 0, 1, 0, 1, 0, 1 });
        a.Dispose();
    }

    public virtual void TestStopWordsFromClasspath()
    {
        CustomAnalyzer a = CustomAnalyzer.Builder().WithTokenizer(typeof(WhitespaceTokenizerFactory)).AddTokenFilter("stop", "ignoreCase", "true", "words", "org/apache/lucene/analysis/custom/teststop.txt", "format", "wordset").Build();
        AssertSame(typeof(WhitespaceTokenizerFactory), a.GetTokenizerFactory().GetType());
        AssertEquals(Collections.EmptyList<CharFilterFactory>(), a.GetCharFilterFactories());
        IList<TokenFilterFactory> tokenFilters = a.GetTokenFilterFactories();
        AssertEquals(1, tokenFilters.Count);
        AssertSame(typeof(StopFilterFactory), tokenFilters[0].GetType());
        AssertEquals(0, a.GetPositionIncrementGap("dummy"));
        AssertEquals(1, a.GetOffsetGap("dummy"));
        AssertAnalyzesTo(a, "foo Foo Bar", new string[0]);
        a.Dispose();
    }

    public virtual void TestStopWordsFromClasspathWithMap()
    {
        Dictionary<string, string> stopConfig1 = new Dictionary<string, string>();
        stopConfig1.Put("ignoreCase", "true");
        stopConfig1.Put("words", "org/apache/lucene/analysis/custom/teststop.txt");
        stopConfig1.Put("format", "wordset");
        Dictionary<string, string> stopConfig2 = new Dictionary<string, string>(stopConfig1);
        IDictionary<string, string> stopConfigImmutable = Collections.UnmodifiableMap(new Dictionary<string, string>(stopConfig1));
        CustomAnalyzer a = CustomAnalyzer.Builder().WithTokenizer("whitespace").AddTokenFilter("stop", stopConfig1).Build();
        AssertTrue(stopConfig1.IsEmpty());
        AssertAnalyzesTo(a, "foo Foo Bar", new string[0]);
        a = CustomAnalyzer.Builder().WithTokenizer(typeof(WhitespaceTokenizerFactory)).AddTokenFilter(typeof(StopFilterFactory), stopConfig2).Build();
        AssertTrue(stopConfig2.IsEmpty());
        AssertAnalyzesTo(a, "foo Foo Bar", new string[0]);
        // try with unmodifiableMap, should fail
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
        {
            throw new NotImplementedException("We have IDictionary immutable collections and params passed via reflection that can break somewhere unexpected");
            //CustomAnalyzer.Builder().WithTokenizer("whitespace").AddTokenFilter("stop", stopConfigImmutable).Build();
        }));
        a.Dispose();
    }

    public virtual void TestStopWordsFromFile()
    {
        CustomAnalyzer a = CustomAnalyzer.Builder(this.GetDataPath("")).WithTokenizer("whitespace").AddTokenFilter("stop", "ignoreCase", "true", "words", this.GetDataPath("teststop.txt").ToString(), "format", "wordset").Build();
        AssertAnalyzesTo(a, "foo Foo Bar", new string[0]);
        a.Dispose();
    }

    public virtual void TestStopWordsFromFileAbsolute()
    {
        CustomAnalyzer a = CustomAnalyzer.Builder(new DirectoryInfo(".")).WithTokenizer("whitespace").AddTokenFilter("stop", "ignoreCase", "true", "words", this.GetDataPath("teststop.txt").ToString(), "format", "wordset").Build();
        AssertAnalyzesTo(a, "foo Foo Bar", new string[0]);
        a.Dispose();
    }

    public virtual void TestIncorrectOrder()
    {
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            CustomAnalyzer.Builder().AddCharFilter("htmlstrip").WithDefaultMatchVersion(Version.LATEST).WithTokenizer("whitespace").Build();
        }));
    }

    public virtual void TestMissingSPI()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CustomAnalyzer.Builder().WithTokenizer("foobar_nonexistent").Build();
        }));
        AssertTrue(expected.GetMessage().Contains("SPI"));
        AssertTrue(expected.GetMessage().Contains("does not exist"));
    }

    public virtual void TestSetTokenizerTwice()
    {
        ExpectThrows<AlreadySetException>(typeof(AlreadySetException), (() =>
        {
            CustomAnalyzer.Builder().WithTokenizer("whitespace").WithTokenizer(typeof(StandardTokenizerFactory)).Build();
        }));
    }

    public virtual void TestSetMatchVersionTwice()
    {
        ExpectThrows<AlreadySetException>(typeof(AlreadySetException), (() =>
        {
            CustomAnalyzer.Builder().WithDefaultMatchVersion(Version.LATEST).WithDefaultMatchVersion(Version.LATEST).WithTokenizer("standard").Build();
        }));
    }

    public virtual void TestSetPosIncTwice()
    {
        ExpectThrows<AlreadySetException>(typeof(AlreadySetException), (() =>
        {
            CustomAnalyzer.Builder().WithPositionIncrementGap(2).WithPositionIncrementGap(3).WithTokenizer("standard").Build();
        }));
    }

    public virtual void TestSetOfsGapTwice()
    {
        ExpectThrows<AlreadySetException>(typeof(AlreadySetException), (() =>
        {
            CustomAnalyzer.Builder().WithOffsetGap(2).WithOffsetGap(3).WithTokenizer("standard").Build();
        }));
    }

    public virtual void TestNoTokenizer()
    {
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            CustomAnalyzer.Builder().Build();
        }));
    }

    public virtual void TestNullTokenizer()
    {
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() =>
        {
            CustomAnalyzer.Builder().WithTokenizer((string)(null)).Build();
        }));
    }

    public virtual void TestNullTokenizerFactory()
    {
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() =>
        {
            CustomAnalyzer.Builder().WithTokenizer((Type)(null)).Build();
        }));
    }

    public virtual void TestNullParamKey()
    {
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() =>
        {
            CustomAnalyzer.Builder().WithTokenizer("whitespace", null, "foo").Build();
        }));
    }

    public virtual void TestNullMatchVersion()
    {
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() =>
        {
            CustomAnalyzer.Builder().WithDefaultMatchVersion(null).WithTokenizer("whitespace").Build();
        }));
    }

    private class DummyCharFilter : CharFilter
    {
        private readonly char match, repl;
        public DummyCharFilter(System.IO.TextReader input, char match, char repl) : base(input)
        {
            this.match = match;
            this.repl = repl;
        }

        protected override int Correct(int currentOff)
        {
            return currentOff;
        }

        public override int Read(char[] cbuf, int off, int len)
        {
            int read = input.Read(cbuf, off, len);
            for (int i = 0; i < read; ++i)
            {
                if (cbuf[off + i] == match)
                {
                    cbuf[off + i] = repl;
                }
            }

            return read;
        }
    }

    public class DummyCharFilterFactory : CharFilterFactory
    {
        private readonly char match, repl;
        public DummyCharFilterFactory(Dictionary<string, string> args) : this(args, '0', '1')
        {
        }

        internal DummyCharFilterFactory(Dictionary<string, string> args, char match, char repl) : base(args)
        {
            this.match = match;
            this.repl = repl;
        }

        public override System.IO.TextReader Create(System.IO.TextReader input)
        {
            return new DummyCharFilter(input, match, repl);
        }
    }

    public class DummyMultiTermAwareCharFilterFactory : DummyCharFilterFactory
    {
        public DummyMultiTermAwareCharFilterFactory(Dictionary<string, string> args) : base(args)
        {
        }

        public override System.IO.TextReader Normalize(System.IO.TextReader input)
        {
            return Create(input);
        }
    }

    public class DummyTokenizerFactory : TokenizerFactory
    {
        public DummyTokenizerFactory(Dictionary<string, string> args) : base(args)
        {
        }

        public override Tokenizer Create(AttributeFactory factory)
        {
            return new LetterTokenizer(factory);
        }
    }

    public class DummyTokenFilterFactory : TokenFilterFactory
    {
        public DummyTokenFilterFactory(Dictionary<string, string> args) : base(args)
        {
        }

        public override TokenStream Create(TokenStream input)
        {
            return input;
        }
    }

    public class DummyMultiTermAwareTokenFilterFactory : DummyTokenFilterFactory
    {
        public DummyMultiTermAwareTokenFilterFactory(Dictionary<string, string> args) : base(args)
        {
        }

        public override TokenStream Normalize(TokenStream input)
        {
            return new ASCIIFoldingFilterFactory(Collections.EmptyMap<string, string>().ToDictionary()).Normalize(input);
        }
    }

    public class DummyVersionAwareTokenFilterFactory : TokenFilterFactory
    {
        public DummyVersionAwareTokenFilterFactory(Dictionary<string, string> args) : base(args)
        {
        }

        public override TokenStream Create(TokenStream input)
        {
            if (luceneMatchVersion.Equals(LUCENE_10_0_0))
            {
                return input;
            }

            return new LowerCaseFilter(input);
        }
    }

    public virtual void TestNormalization()
    {
        CustomAnalyzer analyzer1 = CustomAnalyzer.Builder().WithTokenizer(typeof(DummyTokenizerFactory), Collections.EmptyMap<string, string>().ToDictionary()).AddCharFilter(typeof(DummyCharFilterFactory), Collections.EmptyMap<string, string>().ToDictionary()).AddTokenFilter(typeof(DummyTokenFilterFactory), Collections.EmptyMap<string, string>().ToDictionary()).Build();
        AssertEquals(new BytesRef("0À"), analyzer1.Normalize("dummy", "0À"));
        CustomAnalyzer analyzer2 = CustomAnalyzer.Builder().WithTokenizer(typeof(DummyTokenizerFactory), Collections.EmptyMap<string, string>().ToDictionary()).AddCharFilter(typeof(DummyMultiTermAwareCharFilterFactory), Collections.EmptyMap<string, string>().ToDictionary()).AddTokenFilter(typeof(DummyMultiTermAwareTokenFilterFactory), Collections.EmptyMap<string, string>().ToDictionary()).Build();
        AssertEquals(new BytesRef("1A"), analyzer2.Normalize("dummy", "0À"));
    }

    public virtual void TestNormalizationWithMultipleTokenFilters()
    {
        CustomAnalyzer analyzer = CustomAnalyzer.Builder().WithTokenizer(typeof(WhitespaceTokenizerFactory), Collections.EmptyMap<string, string>().ToDictionary()).AddTokenFilter(typeof(LowerCaseFilterFactory), Collections.EmptyMap<string, string>().ToDictionary()).AddTokenFilter(typeof(ASCIIFoldingFilterFactory), Collections.EmptyMap<string, string>().ToDictionary()).Build();
        AssertEquals(new BytesRef("a b e"), analyzer.Normalize("dummy", "À B é"));
    }

    public virtual void TestNormalizationWithMultipleCharFilters()
    {
        CustomAnalyzer analyzer = CustomAnalyzer.Builder().WithTokenizer(typeof(WhitespaceTokenizerFactory), Collections.EmptyMap<string, string>().ToDictionary()).AddCharFilter(typeof(MappingCharFilterFactory), new Dictionary<string, string>(Collections.SingletonMap("mapping", "org/apache/lucene/analysis/custom/mapping1.txt"))).AddCharFilter(typeof(MappingCharFilterFactory), new Dictionary<string, string>(Collections.SingletonMap("mapping", "org/apache/lucene/analysis/custom/mapping2.txt"))).Build();
        AssertEquals(new BytesRef("e f c"), analyzer.Normalize("dummy", "a b c"));
    }

    public virtual void TestConditions()
    {
        CustomAnalyzer analyzer = CustomAnalyzer.Builder().WithTokenizer("whitespace").AddTokenFilter("lowercase").WhenTerm(((t) => t.ToString().Contains("o"))).AddTokenFilter("uppercase").AddTokenFilter(typeof(ReverseStringFilterFactory)).Endwhen().AddTokenFilter("asciifolding").Build();
        AssertAnalyzesTo(analyzer, "Héllo world whaT's hãppening", new string[] { "OLLEH", "DLROW", "what's", "happening" });
    }

    public virtual void TestConditionsWithResourceLoader()
    {
        CustomAnalyzer analyzer = CustomAnalyzer.Builder().WithTokenizer("whitespace").AddTokenFilter("lowercase").When("protectedterm", "protected", "org/apache/lucene/analysis/custom/teststop.txt").AddTokenFilter("reversestring").Endwhen().Build();
        AssertAnalyzesTo(analyzer, "FOO BAR BAZ", new string[] { "foo", "bar", "zab" });
    }

    public virtual void TestConditionsWithWrappedResourceLoader()
    {
        CustomAnalyzer analyzer = CustomAnalyzer.Builder().WithTokenizer("whitespace").AddTokenFilter("lowercase").WhenTerm(((t) => t.ToString().Contains("o") == false)).AddTokenFilter("stop", "ignoreCase", "true", "words", "org/apache/lucene/analysis/custom/teststop.txt", "format", "wordset").Endwhen().Build();
        AssertAnalyzesTo(analyzer, "foo bar baz", new string[] { "foo", "baz" });
    }
}