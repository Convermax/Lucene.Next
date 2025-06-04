using static Lucene.Tests.Analysis.VocabularyAssert;
using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.En;
public class TestKStemmer : BaseTokenStreamTestCase
{
    private Analyzer a;
    public override void SetUp()
    {
        base.SetUp();
        a = new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            return new TokenStreamComponents(tokenizer, new KStemFilter(tokenizer));
        }
    }

    public override void TearDown()
    {
        a.Dispose();
        base.TearDown();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
    }

    /// <summary>
    /// test the kstemmer optimizations against a bunch of words that were stemmed with the original
    /// java kstemmer (generated from testCreateMap, commented out below).
    /// </summary>
    public virtual void TestVocabulary()
    {
        AssertVocabulary(a, GetDataPath("kstemTestData.zip"), "kstem_examples.txt");
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer1();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new KStemFilter(tokenizer));
        }
    }

    /// <summary>
    /// Requires original java kstem source code to create map.
    /// 
    /// <pre>{@code
    /// String input = getBigDoc();
    /// Reader r = new StringReader(input);
    /// TokenFilter tf = new LowerCaseFilter(new LetterTokenizer(r));
    /// // tf = new KStemFilter(tf);
    /// 
    /// KStemmer kstem = new KStemmer();
    /// Map<String , String> map = new TreeMap<>();
    /// for(;;) {
    ///     Token t = tf.next();
    ///     if (t==null) break;
    ///     String s = t.termText();
    ///     if (map.containsKey(s)) continue;
    ///     map.put(s, kstem.stem(s));
    /// }
    /// 
    /// Writer out = new BufferedWriter(new FileWriter("kstem_examples.txt"));
    /// for (String key : map.keySet()) {
    ///     out.write(key);
    ///     out.write('\t');
    ///     out.write(map.get(key));
    ///     out.write('\n');
    /// }
    /// out.close();
    /// }</pre>
    /// </summary>
    [SkippableFact("Sample map creation code.")]
    public virtual void TestCreateMap()
    {
    }
}