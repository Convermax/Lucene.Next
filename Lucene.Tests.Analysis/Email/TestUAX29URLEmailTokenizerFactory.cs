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

namespace Lucene.Analysis.Email;
public class TestUAX29URLEmailTokenizerFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestUAX29URLEmailTokenizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("Whát's this thing do?");
        Tokenizer stream = TokenizerFactory("UAX29URLEmail").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "Whát's", "this", "thing", "do" });
    }

    public virtual void TestArabic()
    {
        System.IO.TextReader reader = new System.IO.StringReader("الفيلم الوثائقي الأول عن ويكيبيديا يسمى \"الحقيقة بالأرقام: قصة ويكيبيديا\" (بالإنجليزية: Truth in Numbers: The Wikipedia Story)، سيتم إطلاقه في 2008.");
        Tokenizer stream = TokenizerFactory("UAX29URLEmail").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "الفيلم", "الوثائقي", "الأول", "عن", "ويكيبيديا", "يسمى", "الحقيقة", "بالأرقام", "قصة", "ويكيبيديا", "بالإنجليزية", "Truth", "in", "Numbers", "The", "Wikipedia", "Story", "سيتم", "إطلاقه", "في", "2008" });
    }

    public virtual void TestChinese()
    {
        System.IO.TextReader reader = new System.IO.StringReader("我是中国人。 １２３４ Ｔｅｓｔｓ ");
        Tokenizer stream = TokenizerFactory("UAX29URLEmail").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "我", "是", "中", "国", "人", "１２３４", "Ｔｅｓｔｓ" });
    }

    public virtual void TestKorean()
    {
        System.IO.TextReader reader = new System.IO.StringReader("안녕하세요 한글입니다");
        Tokenizer stream = TokenizerFactory("UAX29URLEmail").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "안녕하세요", "한글입니다" });
    }

    public virtual void TestHyphen()
    {
        System.IO.TextReader reader = new System.IO.StringReader("some-dashed-phrase");
        Tokenizer stream = TokenizerFactory("UAX29URLEmail").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "some", "dashed", "phrase" });
    }

    // Test with some URLs from TestUAX29URLEmailTokenizer's
    // urls.from.random.text.with.urls.txt
    public virtual void TestURLs()
    {
        string textWithURLs = "http://johno.jsmf.net/knowhow/ngrams/index.php?table=en-dickens-word-2gram&paragraphs=50&length=200&no-ads=on\n" + " some extra\nWords thrown in here. " + "http://c5-3486.bisynxu.FR/aI.YnNms/" + " samba Halta gamba " + "ftp://119.220.152.185/JgJgdZ/31aW5c/viWlfQSTs5/1c8U5T/ih5rXx/YfUJ/xBW1uHrQo6.R\n" + "M19nq.0URV4A.Me.CC/mj0kgt6hue/dRXv8YVLOw9v/CIOqb\n" + "Https://yu7v33rbt.vC6U3.XN--KPRW13D/y%4fMSzkGFlm/wbDF4m" + " inter Locutio " + "[c2d4::]/%471j5l/j3KFN%AAAn/Fip-NisKH/\n" + "file:///aXvSZS34is/eIgM8s~U5dU4Ifd%c7" + " blah Sirrah woof " + "http://[a42:a7b6::]/qSmxSUU4z/%52qVl4\n";
        System.IO.TextReader reader = new System.IO.StringReader(textWithURLs);
        Tokenizer stream = TokenizerFactory("UAX29URLEmail").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "http://johno.jsmf.net/knowhow/ngrams/index.php?table=en-dickens-word-2gram&paragraphs=50&length=200&no-ads=on", "some", "extra", "Words", "thrown", "in", "here", "http://c5-3486.bisynxu.FR/aI.YnNms/", "samba", "Halta", "gamba", "ftp://119.220.152.185/JgJgdZ/31aW5c/viWlfQSTs5/1c8U5T/ih5rXx/YfUJ/xBW1uHrQo6.R", "M19nq.0URV4A.Me.CC/mj0kgt6hue/dRXv8YVLOw9v/CIOqb", "Https://yu7v33rbt.vC6U3.XN--KPRW13D/y%4fMSzkGFlm/wbDF4m", "inter", "Locutio", "[c2d4::]/%471j5l/j3KFN%AAAn/Fip-NisKH/", "file:///aXvSZS34is/eIgM8s~U5dU4Ifd%c7", "blah", "Sirrah", "woof", "http://[a42:a7b6::]/qSmxSUU4z/%52qVl4" });
    }

    // Test with some emails from TestUAX29URLEmailTokenizer's
    // email.addresses.from.random.text.with.email.addresses.txt
    public virtual void TestEmails()
    {
        string textWithEmails = " some extra\nWords thrown in here. " + "dJ8ngFi@avz13m.CC\n" + "kU-l6DS@[082.015.228.189]\n" + "\"%U\u0012@?\\B\"@Fl2d.md" + " samba Halta gamba " + "Bvd#@tupjv.sn\n" + "SBMm0Nm.oyk70.rMNdd8k.#ru3LI.gMMLBI.0dZRD4d.RVK2nY@au58t.B13albgy4u.mt\n" + "~+Kdz@3mousnl.SE\n" + " inter Locutio " + "C'ts`@Vh4zk.uoafcft-dr753x4odt04q.UY\n" + "}0tzWYDBuy@cSRQAABB9B.7c8xawf75-cyo.PM" + " blah Sirrah woof " + "lMahAA.j/5.RqUjS745.DtkcYdi@d2-4gb-l6.ae\n" + "lv'p@tqk.vj5s0tgl.0dlu7su3iyiaz.dqso.494.3hb76.XN--MGBAAM7A8H\n";
        System.IO.TextReader reader = new System.IO.StringReader(textWithEmails);
        Tokenizer stream = TokenizerFactory("UAX29URLEmail").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "some", "extra", "Words", "thrown", "in", "here", "dJ8ngFi@avz13m.CC", "kU-l6DS@[082.015.228.189]", "\"%U\u0012@?\\B\"@Fl2d.md", "samba", "Halta", "gamba", "Bvd#@tupjv.sn", "SBMm0Nm.oyk70.rMNdd8k.#ru3LI.gMMLBI.0dZRD4d.RVK2nY@au58t.B13albgy4u.mt", "~+Kdz@3mousnl.SE", "inter", "Locutio", "C'ts`@Vh4zk.uoafcft-dr753x4odt04q.UY", "}0tzWYDBuy@cSRQAABB9B.7c8xawf75-cyo.PM", "blah", "Sirrah", "woof", "lMahAA.j/5.RqUjS745.DtkcYdi@d2-4gb-l6.ae", "lv'p@tqk.vj5s0tgl.0dlu7su3iyiaz.dqso.494.3hb76.XN--MGBAAM7A8H" });
    }

    public virtual void TestMaxTokenLength()
    {
        StringBuilder builder = new StringBuilder();
        for (int i = 0; i < 100; ++i)
        {
            // 7 * 100 = 700 char "word"
            builder.Append("abcdefg");
        }

        string longWord = builder.ToString();
        string content = "one two three " + longWord + " four five six";
        System.IO.TextReader reader = new System.IO.StringReader(content);
        Tokenizer stream = TokenizerFactory("UAX29URLEmail", "maxTokenLength", "1000").Create(NewAttributeFactory());
        stream.SetReader(reader);
        AssertTokenStreamContents(stream, new string[] { "one", "two", "three", longWord, "four", "five", "six" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory("UAX29URLEmail", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }

    public virtual void TestIllegalArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenizerFactory("UAX29URLEmail", "maxTokenLength", "-1").Create();
        }));
        AssertTrue(expected.GetMessage().Contains("maxTokenLength must be greater than zero"));
    }
}