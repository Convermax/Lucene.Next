using Org.Apache.Lucene.Analysis;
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

namespace Org.Apache.Lucene.Tests.Analysis;
public class TestMockCharFilter : BaseTokenStreamTestCase
{
    public virtual void Test()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        AssertAnalyzesTo(analyzer, "ab", new string[] { "aab" }, new int[] { 0 }, new int[] { 2 });
        AssertAnalyzesTo(analyzer, "aba", new string[] { "aabaa" }, new int[] { 0 }, new int[] { 3 });
        AssertAnalyzesTo(analyzer, "abcdefga", new string[] { "aabcdefgaa" }, new int[] { 0 }, new int[] { 8 });
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }

        protected override System.IO.TextReader InitReader(string fieldName, System.IO.TextReader reader)
        {
            return new MockCharFilter(reader, 7);
        }
    }
}