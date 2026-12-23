using Lucene.Analysis;
using Lucene.Analysis.En;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis.Th;
public class TestThaiAnalyzer : BaseTokenStreamTestCase
{
    public override void SetUp()
    {
        base.SetUp();
        AssumeTrue("JRE does not support Thai dictionary-based BreakIterator", ThaiTokenizer.DBBI_AVAILABLE);
    }

    /*
     * testcase for offsets
     */
    public virtual void TestOffsets()
    {
        Analyzer analyzer = new ThaiAnalyzer(CharArraySet.EMPTY_SET);
        AssertAnalyzesTo(analyzer, "การที่ได้ต้องแสดงว่างานดี", new string[] { "การ", "ที่", "ได้", "ต้อง", "แสดง", "ว่า", "งาน", "ดี" }, new int[] { 0, 3, 6, 9, 13, 17, 20, 23 }, new int[] { 3, 6, 9, 13, 17, 20, 23, 25 });
        analyzer.Dispose();
    }

    public virtual void TestStopWords()
    {
        Analyzer analyzer = new ThaiAnalyzer();
        AssertAnalyzesTo(analyzer, "การที่ได้ต้องแสดงว่างานดี", new string[] { "แสดง", "งาน", "ดี" }, new int[] { 13, 20, 23 }, new int[] { 17, 23, 25 }, new int[] { 5, 2, 1 });
        analyzer.Dispose();
    }

    /*
     * Test that position increments are adjusted correctly for stopwords.
     */
    // note this test uses stopfilter's stopset
    public virtual void TestPositionIncrements()
    {
        ThaiAnalyzer analyzer = new ThaiAnalyzer(EnglishAnalyzer.ENGLISH_STOP_WORDS_SET);
        AssertAnalyzesTo(analyzer, "การที่ได้ต้อง the แสดงว่างานดี", new string[] { "การ", "ที่", "ได้", "ต้อง", "แสดง", "ว่า", "งาน", "ดี" }, new int[] { 0, 3, 6, 9, 18, 22, 25, 28 }, new int[] { 3, 6, 9, 13, 22, 25, 28, 30 }, new int[] { 1, 1, 1, 1, 2, 1, 1, 1 });
        // case that a stopword is adjacent to thai text, with no whitespace
        AssertAnalyzesTo(analyzer, "การที่ได้ต้องthe แสดงว่างานดี", new string[] { "การ", "ที่", "ได้", "ต้อง", "แสดง", "ว่า", "งาน", "ดี" }, new int[] { 0, 3, 6, 9, 17, 21, 24, 27 }, new int[] { 3, 6, 9, 13, 21, 24, 27, 29 }, new int[] { 1, 1, 1, 1, 2, 1, 1, 1 });
        analyzer.Dispose();
    }

    public virtual void TestReusableTokenStream()
    {
        ThaiAnalyzer analyzer = new ThaiAnalyzer(CharArraySet.EMPTY_SET);
        AssertAnalyzesTo(analyzer, "", new string[] { });
        AssertAnalyzesTo(analyzer, "การที่ได้ต้องแสดงว่างานดี", new string[] { "การ", "ที่", "ได้", "ต้อง", "แสดง", "ว่า", "งาน", "ดี" });
        AssertAnalyzesTo(analyzer, "บริษัทชื่อ XY&Z - คุยกับ xyz@demo.com", new string[] { "บริษัท", "ชื่อ", "xy", "z", "คุย", "กับ", "xyz", "demo.com" });
        analyzer.Dispose();
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        Analyzer analyzer = new ThaiAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }

    /// <summary>
    /// blast some random large strings through the analyzer
    /// </summary>
    public virtual void TestRandomHugeStrings()
    {
        Analyzer analyzer = new ThaiAnalyzer();
        CheckRandomData(Random(), analyzer, 3 * RANDOM_MULTIPLIER, 8192);
        analyzer.Dispose();
    }

    // LUCENE-3044
    public virtual void TestAttributeReuse()
    {
        ThaiAnalyzer analyzer = new ThaiAnalyzer();
        // just consume
        TokenStream ts = analyzer.TokenStream("dummy", "ภาษาไทย");
        AssertTokenStreamContents(ts, new string[] { "ภาษา", "ไทย" });
        // this consumer adds flagsAtt, which this analyzer does not use.
        ts = analyzer.TokenStream("dummy", "ภาษาไทย");
        ts.AddAttribute<Lucene.Analysis.Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        AssertTokenStreamContents(ts, new string[] { "ภาษา", "ไทย" });
        analyzer.Dispose();
    }

    /// <summary>
    /// test we fold digits to latin-1
    /// </summary>
    public virtual void TestDigits()
    {
        ThaiAnalyzer a = new ThaiAnalyzer();
        CheckOneTerm(a, "๑๒๓๔", "1234");
        a.Dispose();
    }

    public virtual void TestTwoSentences()
    {
        Analyzer analyzer = new ThaiAnalyzer(CharArraySet.EMPTY_SET);
        AssertAnalyzesTo(analyzer, "This is a test. การที่ได้ต้องแสดงว่างานดี", new string[] { "this", "is", "a", "test", "การ", "ที่", "ได้", "ต้อง", "แสดง", "ว่า", "งาน", "ดี" }, new int[] { 0, 5, 8, 10, 16, 19, 22, 25, 29, 33, 36, 39 }, new int[] { 4, 7, 9, 14, 19, 22, 25, 29, 33, 36, 39, 41 });
        analyzer.Dispose();
    }

    public virtual void TestMaiyamok()
    {
        Analyzer analyzer = new ThaiAnalyzer(CharArraySet.EMPTY_SET);
        AssertAnalyzesTo(analyzer, "วิ่งเร็วๆ", new string[] { "วิ่ง", "เร็ว", "เร็ว" });
        AssertAnalyzesTo(analyzer, "พูดมากๆ นะ", new string[] { "พูด", "มาก", "มาก", "นะ" });
        analyzer.Dispose();
    }

    /// <summary>
    /// LUCENE-4253, #14730: Test that common content words in compounds are not over-filtered
    /// </summary>
    public virtual void TestCompoundAndContentWordsNotOverFiltered()
    {
        Analyzer analyzer = new ThaiAnalyzer();
        // Issue #14730: "ที่ผ่านมา" should retain "ผ่าน" and "มา"
        AssertAnalyzesTo(analyzer, "ที่ผ่านมา", new string[] { "ผ่าน", "มา" });
        // "เปิดตัวสินค้า" should retain "เปิด"
        AssertAnalyzesTo(analyzer, "เปิดตัวสินค้า", new string[] { "เปิด", "ตัว", "สินค้า" });
        // "ส่งออก" should retain both "ส่ง" and "ออก"
        AssertAnalyzesTo(analyzer, "ส่งออก", new string[] { "ส่ง", "ออก" });
        // "วันหยุด" should retain "วัน"
        AssertAnalyzesTo(analyzer, "วันหยุด", new string[] { "วัน", "หยุด" });
        // "ผลการเรียน" should retain "ผล" and "เรียน"
        AssertAnalyzesTo(analyzer, "ผลการเรียน", new string[] { "ผล", "เรียน" });
        analyzer.Dispose();
    }

    public virtual void TestNormalization()
    {
        Analyzer analyzer = new ThaiAnalyzer(CharArraySet.EMPTY_SET);
        // Double Sara E -> Sara Ae
        AssertAnalyzesTo(analyzer, "\u0E40\u0E40\u0E1B\u0E25\u0E01", new string[] { "\u0E41\u0E1B\u0E25\u0E01" });
        // Decomposed Sara Am -> Sara Am (pre-tokenization allows BreakIterator to properly segment ทำ and งาน)
        AssertAnalyzesTo(analyzer, "\u0E17\u0E4D\u0E32\u0E07\u0E32\u0E19", new string[] { "\u0E17\u0E33", "\u0E07\u0E32\u0E19" });
        // Sentence with double Sara E properly segmented into individual words thanks to ThaiCharFilter
        AssertAnalyzesTo(analyzer, "ฉันรัก\u0E40\u0E40มวมาก", new string[] { "ฉัน", "รัก", "แมว", "มาก" });
        // Duplicate vowels
        AssertAnalyzesTo(analyzer, "\u0E14\u0E35\u0E35", new string[] { "\u0E14\u0E35" });
        analyzer.Dispose();
    }
}