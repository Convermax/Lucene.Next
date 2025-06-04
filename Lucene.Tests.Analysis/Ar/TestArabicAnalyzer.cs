using Lucene.Analysis;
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

namespace Lucene.Analysis.Ar;
public class TestArabicAnalyzer : BaseTokenStreamTestCase
{
    /// <summary>
    /// This test fails with NPE when the stopwords file is missing in classpath
    /// </summary>
    public virtual void TestResourcesAvailable()
    {
        new ArabicAnalyzer().Dispose();
    }

    /// <summary>
    /// Some simple tests showing some features of the analyzer, how some regular forms will conflate
    /// </summary>
    public virtual void TestBasicFeatures()
    {
        ArabicAnalyzer a = new ArabicAnalyzer();
        AssertAnalyzesTo(a, "كبير", new string[] { "كبير" });
        // feminine marker
        AssertAnalyzesTo(a, "كبيرة", new string[] { "كبير" });
        AssertAnalyzesTo(a, "مشروب", new string[] { "مشروب" });
        // plural -at
        AssertAnalyzesTo(a, "مشروبات", new string[] { "مشروب" });
        // plural -in
        AssertAnalyzesTo(a, "أمريكيين", new string[] { "امريك" });
        // singular with bare alif
        AssertAnalyzesTo(a, "امريكي", new string[] { "امريك" });
        AssertAnalyzesTo(a, "كتاب", new string[] { "كتاب" });
        // definite article
        AssertAnalyzesTo(a, "الكتاب", new string[] { "كتاب" });
        AssertAnalyzesTo(a, "ما ملكت أيمانكم", new string[] { "ملكت", "ايمانكم" });
        // stopwords
        AssertAnalyzesTo(a, "الذين ملكت أيمانكم", new string[] { "ملكت", "ايمانكم" });
        a.Dispose();
    }

    /// <summary>
    /// Simple tests to show things are getting reset correctly, etc.
    /// </summary>
    public virtual void TestReusableTokenStream()
    {
        ArabicAnalyzer a = new ArabicAnalyzer();
        AssertAnalyzesTo(a, "كبير", new string[] { "كبير" });
        // feminine marker
        AssertAnalyzesTo(a, "كبيرة", new string[] { "كبير" });
        a.Dispose();
    }

    /// <summary>
    /// Non-arabic text gets treated in a similar way as SimpleAnalyzer.
    /// </summary>
    public virtual void TestEnglishInput()
    {
        ArabicAnalyzer a = new ArabicAnalyzer();
        AssertAnalyzesTo(a, "English text.", new string[] { "english", "text" });
        a.Dispose();
    }

    /// <summary>
    /// Test that custom stopwords work, and are not case-sensitive.
    /// </summary>
    public virtual void TestCustomStopwords()
    {
        CharArraySet set = new CharArraySet(AsSet("the", "and", "a"), false);
        ArabicAnalyzer a = new ArabicAnalyzer(set);
        AssertAnalyzesTo(a, "The quick brown fox.", new string[] { "quick", "brown", "fox" });
        a.Dispose();
    }

    public virtual void TestWithStemExclusionSet()
    {
        CharArraySet set = new CharArraySet(AsSet("ساهدهات"), false);
        ArabicAnalyzer a = new ArabicAnalyzer(CharArraySet.EMPTY_SET, set);
        AssertAnalyzesTo(a, "كبيرة the quick ساهدهات", new string[] { "كبير", "the", "quick", "ساهدهات" });
        AssertAnalyzesTo(a, "كبيرة the quick ساهدهات", new string[] { "كبير", "the", "quick", "ساهدهات" });
        a.Dispose();
        a = new ArabicAnalyzer(CharArraySet.EMPTY_SET, CharArraySet.EMPTY_SET);
        AssertAnalyzesTo(a, "كبيرة the quick ساهدهات", new string[] { "كبير", "the", "quick", "ساهد" });
        AssertAnalyzesTo(a, "كبيرة the quick ساهدهات", new string[] { "كبير", "the", "quick", "ساهد" });
        a.Dispose();
    }

    /// <summary>
    /// test we fold digits to latin-1
    /// </summary>
    public virtual void TestDigits()
    {
        ArabicAnalyzer a = new ArabicAnalyzer();
        CheckOneTerm(a, "١٢٣٤", "1234");
        a.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        ArabicAnalyzer a = new ArabicAnalyzer();
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
        a.Dispose();
    }
}