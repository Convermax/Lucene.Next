using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Analysis;
public class TestDelegatingAnalyzerWrapper : LuceneTestCase
{
    public virtual void TestDelegatesNormalization()
    {
        Analyzer analyzer1 = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false);
        DelegatingAnalyzerWrapper w1 = new AnonymousDelegatingAnalyzerWrapper(Analyzer.GLOBAL_REUSE_STRATEGY, analyzer1);
        AssertEquals(new BytesRef("Ab C"), w1.Normalize("foo", "Ab C"));
        Analyzer analyzer2 = new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, true);
        DelegatingAnalyzerWrapper w2 = new AnonymousDelegatingAnalyzerWrapper1(Analyzer.GLOBAL_REUSE_STRATEGY, analyzer2);
        AssertEquals(new BytesRef("ab c"), w2.Normalize("foo", "Ab C"));
    }

    private sealed class AnonymousDelegatingAnalyzerWrapper : DelegatingAnalyzerWrapper
    {
        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return analyzer1;
        }

        private readonly Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy fallbackStrategy;
        private readonly Analyzer analyzer1;
        public AnonymousDelegatingAnalyzerWrapper(Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy fallbackStrategy, Analyzer analyzer1) : base(fallbackStrategy)
        {
            this.analyzer1 = analyzer1;
        }
    }

    private sealed class AnonymousDelegatingAnalyzerWrapper1 : DelegatingAnalyzerWrapper
    {
        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return analyzer2;
        }

        private readonly Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy fallbackStrategy;
        private readonly Analyzer analyzer2;
        public AnonymousDelegatingAnalyzerWrapper1(Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy fallbackStrategy, Analyzer analyzer2) : base(fallbackStrategy)
        {
            this.analyzer2 = analyzer2;
        }
    }

    public virtual void TestDelegatesAttributeFactory()
    {
        Analyzer analyzer1 = new MockBytesAnalyzer();
        DelegatingAnalyzerWrapper w1 = new AnonymousDelegatingAnalyzerWrapper2(Analyzer.GLOBAL_REUSE_STRATEGY, analyzer1);
        AssertEquals(new BytesRef("Ab C".GetBytes(StandardCharsets.UTF_16LE)), w1.Normalize("foo", "Ab C"));
    }

    private sealed class AnonymousDelegatingAnalyzerWrapper2 : DelegatingAnalyzerWrapper
    {
        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return analyzer1;
        }

        private readonly Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy fallbackStrategy;
        private readonly Analyzer analyzer1;
        public AnonymousDelegatingAnalyzerWrapper2(Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy fallbackStrategy, Analyzer analyzer1) : base(fallbackStrategy)
        {
            this.analyzer1 = analyzer1;
        }
    }

    public virtual void TestDelegatesCharFilter()
    {
        Analyzer analyzer1 = new AnonymousAnalyzer();
        DelegatingAnalyzerWrapper w1 = new AnonymousDelegatingAnalyzerWrapper3(Analyzer.GLOBAL_REUSE_STRATEGY, analyzer1);
        AssertEquals(new BytesRef("az c"), w1.Normalize("foo", "ab c"));
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override System.IO.TextReader InitReaderForNormalization(string fieldName, System.IO.TextReader reader)
        {
            return new DummyCharFilter(reader, 'b', 'z');
        }

        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(AttributeFactory(fieldName));
            return new TokenStreamComponents(tokenizer);
        }
    }

    private sealed class AnonymousDelegatingAnalyzerWrapper3 : DelegatingAnalyzerWrapper
    {
        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return analyzer1;
        }

        private readonly Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy fallbackStrategy;
        private readonly Analyzer analyzer1;
        public AnonymousDelegatingAnalyzerWrapper3(Org.Apache.Lucene.Analysis.Analyzer.ReuseStrategy fallbackStrategy, Analyzer analyzer1) : base(fallbackStrategy)
        {
            this.analyzer1 = analyzer1;
        }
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
}