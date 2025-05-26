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
public class TestMockSynonymFilter : BaseTokenStreamTestCase
{
    /// <summary>
    /// test the mock synonym filter
    /// </summary>
    public virtual void Test()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        AssertAnalyzesTo(analyzer, "dogs", new string[] { "dogs", "dog" }, new int[] { 0, 0 }, new int[] { 4, 4 }, new string[] { "word", "SYNONYM" }, new int[] { 1, 0 }, new int[] { 1, 1 }, true); // check that offsets are correct
        AssertAnalyzesTo(analyzer, "small dogs", new string[] { "small", "dogs", "dog" }, new int[] { 0, 6, 6 }, new int[] { 5, 10, 10 }, new string[] { "word", "word", "SYNONYM" }, new int[] { 1, 1, 0 }, new int[] { 1, 1, 1 }, true); // check that offsets are correct
        AssertAnalyzesTo(analyzer, "dogs running", new string[] { "dogs", "dog", "running" }, new int[] { 0, 0, 5 }, new int[] { 4, 4, 12 }, new string[] { "word", "SYNONYM", "word" }, new int[] { 1, 0, 1 }, new int[] { 1, 1, 1 }, true); // check that offsets are correct
        AssertAnalyzesTo(analyzer, "small dogs running", new string[] { "small", "dogs", "dog", "running" }, new int[] { 0, 6, 6, 11 }, new int[] { 5, 10, 10, 18 }, new string[] { "word", "word", "SYNONYM", "word" }, new int[] { 1, 1, 0, 1 }, new int[] { 1, 1, 1, 1 }, true); // check that offsets are correct
        AssertAnalyzesTo(analyzer, "guinea", new string[] { "guinea" }, new int[] { 0 }, new int[] { 6 }, new string[] { "word" }, new int[] { 1 }, new int[] { 1 }, true); // check that offsets are correct
        AssertAnalyzesTo(analyzer, "pig", new string[] { "pig" }, new int[] { 0 }, new int[] { 3 }, new string[] { "word" }, new int[] { 1 }, new int[] { 1 }, true); // check that offsets are correct
        AssertAnalyzesTo(analyzer, "guinea pig", new string[] { "guinea", "cavy", "pig" }, new int[] { 0, 0, 7 }, new int[] { 6, 10, 10 }, new string[] { "word", "SYNONYM", "word" }, new int[] { 1, 0, 1 }, new int[] { 1, 2, 1 }, true); // check that offsets are correct
        AssertAnalyzesTo(analyzer, "guinea dogs", new string[] { "guinea", "dogs", "dog" }, new int[] { 0, 7, 7 }, new int[] { 6, 11, 11 }, new string[] { "word", "word", "SYNONYM" }, new int[] { 1, 1, 0 }, new int[] { 1, 1, 1 }, true); // check that offsets are correct
        AssertAnalyzesTo(analyzer, "dogs guinea", new string[] { "dogs", "dog", "guinea" }, new int[] { 0, 0, 5 }, new int[] { 4, 4, 11 }, new string[] { "word", "SYNONYM", "word" }, new int[] { 1, 0, 1 }, new int[] { 1, 1, 1 }, true); // check that offsets are correct
        AssertAnalyzesTo(analyzer, "dogs guinea pig", new string[] { "dogs", "dog", "guinea", "cavy", "pig" }, new int[] { 0, 0, 5, 5, 12 }, new int[] { 4, 4, 11, 15, 15 }, new string[] { "word", "SYNONYM", "word", "SYNONYM", "word" }, new int[] { 1, 0, 1, 0, 1 }, new int[] { 1, 1, 1, 2, 1 }, true); // check that offsets are correct
        AssertAnalyzesTo(analyzer, "guinea pig dogs", new string[] { "guinea", "cavy", "pig", "dogs", "dog" }, new int[] { 0, 0, 7, 11, 11 }, new int[] { 6, 10, 10, 15, 15 }, new string[] { "word", "SYNONYM", "word", "word", "SYNONYM" }, new int[] { 1, 0, 1, 1, 0 }, new int[] { 1, 2, 1, 1, 1 }, true); // check that offsets are correct
        AssertAnalyzesTo(analyzer, "small dogs and guinea pig running", new string[] { "small", "dogs", "dog", "and", "guinea", "cavy", "pig", "running" }, new int[] { 0, 6, 6, 11, 15, 15, 22, 26 }, new int[] { 5, 10, 10, 14, 21, 25, 25, 33 }, new string[] { "word", "word", "SYNONYM", "word", "word", "SYNONYM", "word", "word" }, new int[] { 1, 1, 0, 1, 1, 0, 1, 1 }, new int[] { 1, 1, 1, 1, 1, 2, 1, 1 }, true); // check that offsets are correct
        AssertAnalyzesTo(analyzer, "small guinea pig and dogs running", new string[] { "small", "guinea", "cavy", "pig", "and", "dogs", "dog", "running" }, new int[] { 0, 6, 6, 13, 17, 21, 21, 26 }, new int[] { 5, 12, 16, 16, 20, 25, 25, 33 }, new string[] { "word", "word", "SYNONYM", "word", "word", "word", "SYNONYM", "word" }, new int[] { 1, 1, 0, 1, 1, 1, 0, 1 }, new int[] { 1, 1, 2, 1, 1, 1, 1, 1 }, true); // check that offsets are correct
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer();
            return new TokenStreamComponents(tokenizer, new MockSynonymFilter(tokenizer));
        }
    }
}