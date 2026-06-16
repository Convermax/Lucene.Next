using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Analysis.Standard;
using Lucene.Tests.Util;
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

namespace Lucene.Analysis.Email;
public class TestUAX29URLEmailTokenizer : BaseTokenStreamTestCase
{
    // LUCENE-5440: extremely slow tokenization of text matching email <local-part> (before the '@')
    [Nightly]
    public virtual void TestLongEMAILatomText()
    {
        // EMAILatomText = [A-Za-z0-9!#$%&'*+-/=?\^_`{|}~]
        char[] emailAtomChars = "!#$%&'*+,-./0123456789=?ABCDEFGHIJKLMNOPQRSTUVWXYZ^_`abcdefghijklmnopqrstuvwxyz{|}~".ToCharArray();
        StringBuilder builder = new StringBuilder();
        int numChars = TestUtil.NextInt(Random(), 100 * 1024, 3 * 1024 * 1024);
        for (int i = 0; i < numChars; ++i)
        {
            builder.Append(emailAtomChars[Random().NextInt(emailAtomChars.Length)]);
        }

        int tokenCount = 0;
        UAX29URLEmailTokenizer ts = new UAX29URLEmailTokenizer();
        string text = builder.ToString();
        ts.SetReader(new System.IO.StringReader(text));
        ts.Reset();
        while (ts.IncrementToken())
        {
            tokenCount++;
        }

        ts.End();
        ts.Dispose();
        AssertTrue(tokenCount > 0);
        tokenCount = 0;
        int newBufferSize = TestUtil.NextInt(Random(), 200, 8192);
        ts.SetMaxTokenLength(newBufferSize);
        ts.SetReader(new System.IO.StringReader(text));
        ts.Reset();
        while (ts.IncrementToken())
        {
            tokenCount++;
        }

        ts.End();
        ts.Dispose();
        AssertTrue(tokenCount > 0);
    }

    public virtual void TestHugeDoc()
    {
        StringBuilder sb = new StringBuilder();
        char[] whitespace = new char[4094];
        DummyArrays.Fill(whitespace, ' ');
        sb.Append(whitespace);
        sb.Append("testing 1234");
        string input = sb.ToString();
        UAX29URLEmailTokenizer tokenizer = new UAX29URLEmailTokenizer(NewAttributeFactory());
        tokenizer.SetReader(new System.IO.StringReader(input));
        BaseTokenStreamTestCase.AssertTokenStreamContents(tokenizer, new string[] { "testing", "1234" });
    }

    private Analyzer a, urlAnalyzer, emailAnalyzer;
    public override void SetUp()
    {
        base.SetUp();
        a = new AnonymousAnalyzer();
        urlAnalyzer = new AnonymousAnalyzer1();
        emailAnalyzer = new AnonymousAnalyzer2();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new UAX29URLEmailTokenizer(NewAttributeFactory());
            return new TokenStreamComponents(tokenizer);
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            UAX29URLEmailTokenizer tokenizer = new UAX29URLEmailTokenizer(NewAttributeFactory());
            tokenizer.SetMaxTokenLength(UAX29URLEmailTokenizer.MAX_TOKEN_LENGTH_LIMIT); // Tokenize arbitrary length URLs
            TokenFilter filter = new URLFilter(tokenizer);
            return new TokenStreamComponents(tokenizer, filter);
        }
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            UAX29URLEmailTokenizer tokenizer = new UAX29URLEmailTokenizer(NewAttributeFactory());
            TokenFilter filter = new EmailFilter(tokenizer);
            return new TokenStreamComponents(tokenizer, filter);
        }
    }

    public override void TearDown()
    {
        IOUtils.Dispose(a, urlAnalyzer, emailAnalyzer);
        base.TearDown();
    }

    /// <summary>
    /// Passes through tokens with type "<URL>" and blocks all other types.
    /// </summary>
    private class URLFilter : TokenFilter
    {
        private readonly TypeAttribute typeAtt = AddAttribute(typeof(TypeAttribute));
        public URLFilter(TokenStream @in) : base(@in)
        {
        }

        public override bool IncrementToken()
        {
            bool isTokenAvailable = false;
            while (input.IncrementToken())
            {
                if (typeAtt.Type() == UAX29URLEmailTokenizer.TOKEN_TYPES[UAX29URLEmailTokenizer.URL])
                {
                    isTokenAvailable = true;
                    break;
                }
            }

            return isTokenAvailable;
        }
    }

    /// <summary>
    /// Passes through tokens with type "<EMAIL>" and blocks all other types.
    /// </summary>
    private class EmailFilter : TokenFilter
    {
        private readonly TypeAttribute typeAtt = AddAttribute(typeof(TypeAttribute));
        public EmailFilter(TokenStream @in) : base(@in)
        {
        }

        public override bool IncrementToken()
        {
            bool isTokenAvailable = false;
            while (input.IncrementToken())
            {
                if (typeAtt.Type() == UAX29URLEmailTokenizer.TOKEN_TYPES[UAX29URLEmailTokenizer.EMAIL])
                {
                    isTokenAvailable = true;
                    break;
                }
            }

            return isTokenAvailable;
        }
    }

    public virtual void TestArmenian()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "Վիքիպեդիայի 13 միլիոն հոդվածները (4,600` հայերեն վիքիպեդիայում) գրվել են կամավորների կողմից ու համարյա բոլոր հոդվածները կարող է խմբագրել ցանկաց մարդ ով կարող է բացել Վիքիպեդիայի կայքը։", new string[] { "Վիքիպեդիայի", "13", "միլիոն", "հոդվածները", "4,600", "հայերեն", "վիքիպեդիայում", "գրվել", "են", "կամավորների", "կողմից", "ու", "համարյա", "բոլոր", "հոդվածները", "կարող", "է", "խմբագրել", "ցանկաց", "մարդ", "ով", "կարող", "է", "բացել", "Վիքիպեդիայի", "կայքը" });
    }

    public virtual void TestAmharic()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "ዊኪፔድያ የባለ ብዙ ቋንቋ የተሟላ ትክክለኛና ነጻ መዝገበ ዕውቀት (ኢንሳይክሎፒዲያ) ነው። ማንኛውም", new string[] { "ዊኪፔድያ", "የባለ", "ብዙ", "ቋንቋ", "የተሟላ", "ትክክለኛና", "ነጻ", "መዝገበ", "ዕውቀት", "ኢንሳይክሎፒዲያ", "ነው", "ማንኛውም" });
    }

    public virtual void TestArabic()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "الفيلم الوثائقي الأول عن ويكيبيديا يسمى \"الحقيقة بالأرقام: قصة ويكيبيديا\" (بالإنجليزية: Truth in Numbers: The Wikipedia Story)، سيتم إطلاقه في 2008.", new string[] { "الفيلم", "الوثائقي", "الأول", "عن", "ويكيبيديا", "يسمى", "الحقيقة", "بالأرقام", "قصة", "ويكيبيديا", "بالإنجليزية", "Truth", "in", "Numbers", "The", "Wikipedia", "Story", "سيتم", "إطلاقه", "في", "2008" });
    }

    public virtual void TestAramaic()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "ܘܝܩܝܦܕܝܐ (ܐܢܓܠܝܐ: Wikipedia) ܗܘ ܐܝܢܣܩܠܘܦܕܝܐ ܚܐܪܬܐ ܕܐܢܛܪܢܛ ܒܠܫܢ̈ܐ ܣܓܝܐ̈ܐ܂ ܫܡܗ ܐܬܐ ܡܢ ܡ̈ܠܬܐ ܕ\"ܘܝܩܝ\" ܘ\"ܐܝܢܣܩܠܘܦܕܝܐ\"܀", new string[] { "ܘܝܩܝܦܕܝܐ", "ܐܢܓܠܝܐ", "Wikipedia", "ܗܘ", "ܐܝܢܣܩܠܘܦܕܝܐ", "ܚܐܪܬܐ", "ܕܐܢܛܪܢܛ", "ܒܠܫܢ̈ܐ", "ܣܓܝܐ̈ܐ", "ܫܡܗ", "ܐܬܐ", "ܡܢ", "ܡ̈ܠܬܐ", "ܕ", "ܘܝܩܝ", "ܘ", "ܐܝܢܣܩܠܘܦܕܝܐ" });
    }

    public virtual void TestBengali()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "এই বিশ্বকোষ পরিচালনা করে উইকিমিডিয়া ফাউন্ডেশন (একটি অলাভজনক সংস্থা)। উইকিপিডিয়ার শুরু ১৫ জানুয়ারি, ২০০১ সালে। এখন পর্যন্ত ২০০টিরও বেশী ভাষায় উইকিপিডিয়া রয়েছে।", new string[] { "এই", "বিশ্বকোষ", "পরিচালনা", "করে", "উইকিমিডিয়া", "ফাউন্ডেশন", "একটি", "অলাভজনক", "সংস্থা", "উইকিপিডিয়ার", "শুরু", "১৫", "জানুয়ারি", "২০০১", "সালে", "এখন", "পর্যন্ত", "২০০টিরও", "বেশী", "ভাষায়", "উইকিপিডিয়া", "রয়েছে" });
    }

    public virtual void TestFarsi()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "ویکی پدیای انگلیسی در تاریخ ۲۵ دی ۱۳۷۹ به صورت مکملی برای دانشنامهٔ تخصصی نوپدیا نوشته شد.", new string[] { "ویکی", "پدیای", "انگلیسی", "در", "تاریخ", "۲۵", "دی", "۱۳۷۹", "به", "صورت", "مکملی", "برای", "دانشنامهٔ", "تخصصی", "نوپدیا", "نوشته", "شد" });
    }

    public virtual void TestGreek()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "Γράφεται σε συνεργασία από εθελοντές με το λογισμικό wiki, κάτι που σημαίνει ότι άρθρα μπορεί να προστεθούν ή να αλλάξουν από τον καθένα.", new string[] { "Γράφεται", "σε", "συνεργασία", "από", "εθελοντές", "με", "το", "λογισμικό", "wiki", "κάτι", "που", "σημαίνει", "ότι", "άρθρα", "μπορεί", "να", "προστεθούν", "ή", "να", "αλλάξουν", "από", "τον", "καθένα" });
    }

    public virtual void TestThai()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "การที่ได้ต้องแสดงว่างานดี. แล้วเธอจะไปไหน? ๑๒๓๔", new string[] { "การที่ได้ต้องแสดงว่างานดี", "แล้วเธอจะไปไหน", "๑๒๓๔" });
    }

    public virtual void TestLao()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "ສາທາລະນະລັດ ປະຊາທິປະໄຕ ປະຊາຊົນລາວ", new string[] { "ສາທາລະນະລັດ", "ປະຊາທິປະໄຕ", "ປະຊາຊົນລາວ" });
    }

    public virtual void TestTibetan()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "སྣོན་མཛོད་དང་ལས་འདིས་བོད་ཡིག་མི་ཉམས་གོང་འཕེལ་དུ་གཏོང་བར་ཧ་ཅང་དགེ་མཚན་མཆིས་སོ། །", new string[] { "སྣོན", "མཛོད", "དང", "ལས", "འདིས", "བོད", "ཡིག", "མི", "ཉམས", "གོང", "འཕེལ", "དུ", "གཏོང", "བར", "ཧ", "ཅང", "དགེ", "མཚན", "མཆིས", "སོ" });
    }

    /*
     * For chinese, tokenize as char (these can later form bigrams or whatever)
     */
    public virtual void TestChinese()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "我是中国人。 １２３４ Ｔｅｓｔｓ ", new string[] { "我", "是", "中", "国", "人", "１２３４", "Ｔｅｓｔｓ" });
    }

    public virtual void TestEmpty()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "", new string[] { });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, ".", new string[] { });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, " ", new string[] { });
    }

    public virtual void TestLUCENE1545()
    {
        /*
         * Standard analyzer does not correctly tokenize combining character U+0364 COMBINING LATIN SMALL LETTRE E.
         * The word "moͤchte" is incorrectly tokenized into "mo" "chte", the combining character is lost.
         * Expected result is only on token "moͤchte".
         */
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "moͤchte", new string[] { "moͤchte" });
    }

    /* Tests from StandardAnalyzer, just to show behavior is similar */
    public virtual void TestAlphanumericSA()
    {
        // alphanumeric tokens
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "B2B", new string[] { "B2B" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "2B", new string[] { "2B" });
    }

    public virtual void TestDelimitersSA()
    {
        // other delimiters: "-", "/", ","
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "some-dashed-phrase", new string[] { "some", "dashed", "phrase" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "dogs,chase,cats", new string[] { "dogs", "chase", "cats" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "ac/dc", new string[] { "ac", "dc" });
    }

    public virtual void TestApostrophesSA()
    {
        // internal apostrophes: O'Reilly, you're, O'Reilly's
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "O'Reilly", new string[] { "O'Reilly" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "you're", new string[] { "you're" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "she's", new string[] { "she's" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "Jim's", new string[] { "Jim's" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "don't", new string[] { "don't" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "O'Reilly's", new string[] { "O'Reilly's" });
    }

    public virtual void TestNumericSA()
    {
        // floating point, serial, model numbers, ip addresses, etc.
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "21.35", new string[] { "21.35" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "R2D2 C3PO", new string[] { "R2D2", "C3PO" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "216.239.63.104", new string[] { "216.239.63.104" });
    }

    public virtual void TestTextWithNumbersSA()
    {
        // numbers
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "David has 5000 bones", new string[] { "David", "has", "5000", "bones" });
    }

    public virtual void TestVariousTextSA()
    {
        // various
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "C embedded developers wanted", new string[] { "C", "embedded", "developers", "wanted" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "foo bar FOO BAR", new string[] { "foo", "bar", "FOO", "BAR" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "foo      bar .  FOO <> BAR", new string[] { "foo", "bar", "FOO", "BAR" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "\"QUOTED\" word", new string[] { "QUOTED", "word" });
    }

    public virtual void TestKoreanSA()
    {
        // Korean words
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "안녕하세요 한글입니다", new string[] { "안녕하세요", "한글입니다" });
    }

    public virtual void TestOffsets()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "David has 5000 bones", new string[] { "David", "has", "5000", "bones" }, new int[] { 0, 6, 10, 15 }, new int[] { 5, 9, 14, 20 });
    }

    public virtual void TestTypes()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "David has 5000 bones", new string[] { "David", "has", "5000", "bones" }, new string[] { "<ALPHANUM>", "<ALPHANUM>", "<NUM>", "<ALPHANUM>" });
    }

    public virtual void TestWikiURLs()
    {
        System.IO.TextReader reader = null;
        string luceneResourcesWikiPage;
        try
        {
            reader = new System.IO.StreamReader(GetType().GetResourceAsStream("LuceneResourcesWikiPage.html"), StandardCharsets.UTF_8);
            StringBuilder builder = new StringBuilder();
            char[] buffer = new char[1024];
            int numCharsRead;
            while (-1 != (numCharsRead = reader.Read(buffer)))
            {
                builder.Append(buffer, 0, numCharsRead);
            }

            luceneResourcesWikiPage = builder.ToString();
        }
        finally
        {
            if (null != reader)
            {
                reader.Dispose();
            }
        }

        AssertTrue(null != luceneResourcesWikiPage && luceneResourcesWikiPage.Length() > 0);
        System.IO.StreamReader bufferedReader = null;
        string[] urls;
        try
        {
            IList<string> urlList = new List();
            bufferedReader = new System.IO.StreamReader(new System.IO.StreamReader(GetType().GetResourceAsStream("LuceneResourcesWikiPageURLs.txt"), StandardCharsets.UTF_8));
            string line;
            while (null != (line = bufferedReader.ReadLine()))
            {
                line = line.Trim();
                if (line.Length() > 0)
                {
                    urlList.Add(line);
                }
            }

            urls = urlList.ToArray<String[]>();
        }
        finally
        {
            if (null != bufferedReader)
            {
                bufferedReader.Dispose();
            }
        }

        AssertTrue(null != urls && urls.Length > 0);
        BaseTokenStreamTestCase.AssertAnalyzesTo(urlAnalyzer, luceneResourcesWikiPage, urls);
    }

    public virtual void TestEmails()
    {
        System.IO.TextReader reader = null;
        string randomTextWithEmails;
        try
        {
            reader = new System.IO.StreamReader(GetType().GetResourceAsStream("random.text.with.email.addresses.txt"), StandardCharsets.UTF_8);
            StringBuilder builder = new StringBuilder();
            char[] buffer = new char[1024];
            int numCharsRead;
            while (-1 != (numCharsRead = reader.Read(buffer)))
            {
                builder.Append(buffer, 0, numCharsRead);
            }

            randomTextWithEmails = builder.ToString();
        }
        finally
        {
            if (null != reader)
            {
                reader.Dispose();
            }
        }

        AssertTrue(null != randomTextWithEmails && randomTextWithEmails.Length() > 0);
        System.IO.StreamReader bufferedReader = null;
        string[] emails;
        try
        {
            IList<string> emailList = new List();
            bufferedReader = new System.IO.StreamReader(new System.IO.StreamReader(GetType().GetResourceAsStream("email.addresses.from.random.text.with.email.addresses.txt"), StandardCharsets.UTF_8));
            string line;
            while (null != (line = bufferedReader.ReadLine()))
            {
                line = line.Trim();
                if (line.Length() > 0)
                {
                    emailList.Add(line);
                }
            }

            emails = emailList.ToArray<String[]>();
        }
        finally
        {
            if (null != bufferedReader)
            {
                bufferedReader.Dispose();
            }
        }

        AssertTrue(null != emails && emails.Length > 0);
        BaseTokenStreamTestCase.AssertAnalyzesTo(emailAnalyzer, randomTextWithEmails, emails);
    }

    public virtual void TestMailtoSchemeEmails()
    {
        // See LUCENE-3880
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "mailto:test@example.org", new string[] { "mailto", "test@example.org" }, new string[] { "<ALPHANUM>", "<EMAIL>" });
        // TODO: Support full mailto: scheme URIs. See RFC 6068: http://tools.ietf.org/html/rfc6068
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "mailto:personA@example.com,personB@example.com?cc=personC@example.com" + "&subject=Subjectivity&body=Corpusivity%20or%20something%20like%20that", new string[] { "mailto", "personA@example.com", "personB@example.com", "?cc=personC@example.com", "subject", "Subjectivity", "body", "Corpusivity", "20or", "20something", "20like", "20that" }, new string[] { "<ALPHANUM>", "<EMAIL>", "<EMAIL>", "<EMAIL>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>", "<ALPHANUM>" });
    }

    public virtual void TestURLs()
    {
        System.IO.TextReader reader = null;
        string randomTextWithURLs;
        try
        {
            reader = new System.IO.StreamReader(GetType().GetResourceAsStream("random.text.with.urls.txt"), StandardCharsets.UTF_8);
            StringBuilder builder = new StringBuilder();
            char[] buffer = new char[1024];
            int numCharsRead;
            while (-1 != (numCharsRead = reader.Read(buffer)))
            {
                builder.Append(buffer, 0, numCharsRead);
            }

            randomTextWithURLs = builder.ToString();
        }
        finally
        {
            if (null != reader)
            {
                reader.Dispose();
            }
        }

        AssertTrue(null != randomTextWithURLs && randomTextWithURLs.Length() > 0);
        System.IO.StreamReader bufferedReader = null;
        string[] urls;
        try
        {
            IList<string> urlList = new List();
            bufferedReader = new System.IO.StreamReader(new System.IO.StreamReader(GetType().GetResourceAsStream("urls.from.random.text.with.urls.txt"), StandardCharsets.UTF_8));
            string line;
            while (null != (line = bufferedReader.ReadLine()))
            {
                line = line.Trim();
                if (line.Length() > 0)
                {
                    urlList.Add(line);
                }
            }

            urls = urlList.ToArray<String[]>();
        }
        finally
        {
            if (null != bufferedReader)
            {
                bufferedReader.Dispose();
            }
        }

        AssertTrue(null != urls && urls.Length > 0);
        BaseTokenStreamTestCase.AssertAnalyzesTo(urlAnalyzer, randomTextWithURLs, urls);
    }

    public virtual void TestUnicodeWordBreaks()
    {
        WordBreakTestUnicode_12_1_0.Test(a);
    }

    public virtual void TestSupplementary()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "𩬅艱鍟䇹愯瀛", new string[] { "𩬅", "艱", "鍟", "䇹", "愯", "瀛" }, new string[] { "<IDEOGRAPHIC>", "<IDEOGRAPHIC>", "<IDEOGRAPHIC>", "<IDEOGRAPHIC>", "<IDEOGRAPHIC>", "<IDEOGRAPHIC>" });
    }

    public virtual void TestKorean()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "훈민정음", new string[] { "훈민정음" }, new string[] { "<HANGUL>" });
    }

    public virtual void TestJapanese()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "仮名遣い カタカナ", new string[] { "仮", "名", "遣", "い", "カタカナ" }, new string[] { "<IDEOGRAPHIC>", "<IDEOGRAPHIC>", "<IDEOGRAPHIC>", "<HIRAGANA>", "<KATAKANA>" });
    }

    public virtual void TestCombiningMarks()
    {
        // hiragana
        CheckOneTerm(a, "ざ", "ざ");
        // katakana
        CheckOneTerm(a, "ザ", "ザ");
        // ideographic
        CheckOneTerm(a, "壹゙", "壹゙");
        // hangul
        CheckOneTerm(a, "아゙", "아゙");
    }

    /// <summary>
    /// Multiple consecutive chars in \p{Word_Break = MidLetter}, \p{Word_Break = MidNumLet}, and/or
    /// \p{Word_Break = MidNum} should trigger a token split.
    /// </summary>
    public virtual void TestMid()
    {
        // ':' is in \p{WB:MidLetter}, which should trigger a split unless there is a Letter char on
        // both sides
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "A:B", new string[] { "A:B" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "A::B", new string[] { "A", "B" });
        // '.' is in \p{WB:MidNumLet}, which should trigger a split unless there is a Letter or Numeric
        // char on both sides
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "1.2", new string[] { "1.2" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "A.B", new string[] { "A.B" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "1..2", new string[] { "1", "2" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "A..B", new string[] { "A", "B" });
        // ',' is in \p{WB:MidNum}, which should trigger a split unless there is a Numeric char on both
        // sides
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "1,2", new string[] { "1,2" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "1,,2", new string[] { "1", "2" });
        // Mixed consecutive \p{WB:MidLetter} and \p{WB:MidNumLet} should trigger a split
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "A.:B", new string[] { "A", "B" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "A:.B", new string[] { "A", "B" });
        // Mixed consecutive \p{WB:MidNum} and \p{WB:MidNumLet} should trigger a split
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "1,.2", new string[] { "1", "2" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "1.,2", new string[] { "1", "2" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "A:B_A:B", new string[] { "A:B_A:B" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "A:B_A::B", new string[] { "A:B_A", "B" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "1.2_1.2", new string[] { "1.2_1.2" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "A.B_A.B", new string[] { "A.B_A.B" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "1.2_1..2", new string[] { "1.2_1", "2" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "A.B_A..B", new string[] { "A.B_A", "B" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "1,2_1,2", new string[] { "1,2_1,2" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "1,2_1,,2", new string[] { "1,2_1", "2" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "C_A.:B", new string[] { "C_A", "B" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "C_A:.B", new string[] { "C_A", "B" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "3_1,.2", new string[] { "3_1", "2" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "3_1.,2", new string[] { "3_1", "2" });
    }

    /// <summary>
    /// simple emoji
    /// </summary>
    public virtual void TestEmoji()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "💩 💩💩", new string[] { "💩", "💩", "💩" }, new string[] { "<EMOJI>", "<EMOJI>", "<EMOJI>" });
    }

    /// <summary>
    /// emoji zwj sequence
    /// </summary>
    public virtual void TestEmojiSequence()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "👩‍❤️‍👩", new string[] { "👩‍❤️‍👩" }, new string[] { "<EMOJI>" });
    }

    /// <summary>
    /// emoji zwj sequence with fitzpatrick modifier
    /// </summary>
    public virtual void TestEmojiSequenceWithModifier()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "👨🏼‍⚕️", new string[] { "👨🏼‍⚕️" }, new string[] { "<EMOJI>" });
    }

    /// <summary>
    /// regional indicator
    /// </summary>
    public virtual void TestEmojiRegionalIndicator()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "🇺🇸🇺🇸", new string[] { "🇺🇸", "🇺🇸" }, new string[] { "<EMOJI>", "<EMOJI>" });
    }

    /// <summary>
    /// variation sequence
    /// </summary>
    public virtual void TestEmojiVariationSequence()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "#️⃣", new string[] { "#️⃣" }, new string[] { "<EMOJI>" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "3️⃣", new string[] { "3️⃣" }, new string[] { "<EMOJI>" });
        // text presentation sequences
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "#︎", new string[] { }, new string[] { });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "3︎", new string[] { "3︎" }, new string[] { "<NUM>" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "⭕︎", new string[] { "⭕" }, new string[] { "<EMOJI>" });
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "⭕︎‍⭕︎", new string[] { "⭕", "‍⭕" }, new string[] { "<EMOJI>", "<EMOJI>" });
    }

    public virtual void TestEmojiTagSequence()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "🏴󠁧󠁢󠁥󠁮󠁧󠁿", new string[] { "🏴󠁧󠁢󠁥󠁮󠁧󠁿" }, new string[] { "<EMOJI>" });
    }

    public virtual void TestEmojiTokenization()
    {
        // simple emoji around latin
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "poo💩poo", new string[] { "poo", "💩", "poo" }, new string[] { "<ALPHANUM>", "<EMOJI>", "<ALPHANUM>" });
        // simple emoji around non-latin
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "💩中國💩", new string[] { "💩", "中", "國", "💩" }, new string[] { "<EMOJI>", "<IDEOGRAPHIC>", "<IDEOGRAPHIC>", "<EMOJI>" });
    }

    public virtual void TestUnicodeEmojiTests()
    {
        EmojiTokenizationTestUnicode_12_1.Test(a);
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CheckRandomData(Random(), a, 200 * RANDOM_MULTIPLIER);
    }

    /// <summary>
    /// blast some random large strings through the analyzer
    /// </summary>
    public virtual void TestRandomHugeStrings()
    {
        Random random = Random();
        CheckRandomData(random, a, 3 * RANDOM_MULTIPLIER, 8192);
    }

    public virtual void TestExampleURLs()
    {
        Stream<string> TLDs;
        using (System.IO.Stream @is = GetType().GetResourceAsStream("TLDs.txt"))
        {
            TLDs = Stream.Of(new string (@is.ReadAllBytes(), StandardCharsets.UTF_8).Split("\n")).Filter(((line) => !line.Trim().StartsWith("#") && !line.IsBlank()));
        }

        Analyzer analyzer = new AnonymousAnalyzer3();
        foreach (string tld in TLDs.ToList())
        {
            string URL = "example." + tld;
            BaseTokenStreamTestCase.AssertAnalyzesTo(analyzer, URL, new string[] { URL }, new string[] { "<URL>" });
        }
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new UAX29URLEmailTokenizer(NewAttributeFactory()));
        }
    }

    public virtual void TestEmailTokenization()
    {
        BaseTokenStreamTestCase.AssertAnalyzesTo(a, "foo,bar@yahoo.com", new string[] { "foo", "bar@yahoo.com" }, new string[] { "<ALPHANUM>", "<EMAIL>" });
    }
}