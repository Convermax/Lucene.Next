using System.Text;
using J2N;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Analysis.Standard;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Analysis.Standard;

public class TestStandardAnalyzer : BaseTokenStreamTestCase, IDisposable
{
    // LUCENE-5897: slow tokenization of strings of the form
    // (\p{WB:ExtendNumLet}[\p{WB:Format}\p{WB:Extend}]*)+
    public virtual void TestLargePartiallyMatchingToken()
    {
        // TODO: get these lists of chars matching a property from ICU4J
        // http://www.unicode.org/Public/6.3.0/ucd/auxiliary/WordBreakProperty.txt
        char[] WordBreak_ExtendNumLet_chars = "_‿⁀⁔︳︴﹍﹎﹏＿".ToCharArray();
        // http://www.unicode.org/Public/6.3.0/ucd/auxiliary/WordBreakProperty.txt
        int[] WordBreak_Format_chars = new[]
        {
            0xAD,
            0x600,
            0x61C,
            0x6DD,
            0x70F,
            0x180E,
            0x200E,
            0x202A,
            0x2060,
            0x2066,
            0xFEFF,
            0xFFF9,
            0x110BD,
            0x1D173,
            0xE0001,
            0xE0020
        };
        // http://www.unicode.org/Public/6.3.0/ucd/auxiliary/WordBreakProperty.txt
        int[] WordBreak_Extend_chars = new[]
        {
            0x300,
            0x483,
            0x591,
            0x5bf,
            0x5c1,
            0x5c4,
            0x5c7,
            0x610,
            0x64b,
            0x670,
            0x6d6,
            0x6df,
            0x6e7,
            0x6ea,
            0x711,
            0x730,
            0x7a6,
            0x7eb,
            0x816,
            0x81b,
            0x825,
            0x829,
            0x859,
            0x8e4,
            0x900,
            0x93a,
            0x93e,
            0x951,
            0x962,
            0x981,
            0x9bc,
            0x9be,
            0x9c7,
            0x9cb,
            0x9d7,
            0x9e2,
            0xa01,
            0xa3c,
            0xa3e,
            0xa47,
            0xa4b,
            0xa51,
            0xa70,
            0xa75,
            0xa81,
            0xabc,
            0xabe,
            0xac7,
            0xacb,
            0xae2,
            0xb01,
            0xb3c,
            0xb3e,
            0xb47,
            0xb4b,
            0xb56,
            0xb62,
            0xb82,
            0xbbe,
            0xbc6,
            0xbca,
            0xbd7,
            0xc01,
            0xc3e,
            0xc46,
            0xc4a,
            0xc55,
            0xc62,
            0xc82,
            0xcbc,
            0xcbe,
            0xcc6,
            0xcca,
            0xcd5,
            0xce2,
            0xd02,
            0xd3e,
            0xd46,
            0xd4a,
            0xd57,
            0xd62,
            0xd82,
            0xdca,
            0xdcf,
            0xdd6,
            0xdd8,
            0xdf2,
            0xe31,
            0xe34,
            0xe47,
            0xeb1,
            0xeb4,
            0xebb,
            0xec8,
            0xf18,
            0xf35,
            0xf37,
            0xf39,
            0xf3e,
            0xf71,
            0xf86,
            0xf8d,
            0xf99,
            0xfc6,
            0x102b,
            0x1056,
            0x105e,
            0x1062,
            0x1067,
            0x1071,
            0x1082,
            0x108f,
            0x109a,
            0x135d,
            0x1712,
            0x1732,
            0x1752,
            0x1772,
            0x17b4,
            0x17dd,
            0x180b,
            0x18a9,
            0x1920,
            0x1930,
            0x19b0,
            0x19c8,
            0x1a17,
            0x1a55,
            0x1a60,
            0x1a7f,
            0x1b00,
            0x1b34,
            0x1b6b,
            0x1b80,
            0x1ba1,
            0x1be6,
            0x1c24,
            0x1cd0,
            0x1cd4,
            0x1ced,
            0x1cf2,
            0x1dc0,
            0x1dfc,
            0x200c,
            0x20d0,
            0x2cef,
            0x2d7f,
            0x2de0,
            0x302a,
            0x3099,
            0xa66f,
            0xa674,
            0xa69f,
            0xa6f0,
            0xa802,
            0xa806,
            0xa80b,
            0xa823,
            0xa880,
            0xa8b4,
            0xa8e0,
            0xa926,
            0xa947,
            0xa980,
            0xa9b3,
            0xaa29,
            0xaa43,
            0xaa4c,
            0xaa7b,
            0xaab0,
            0xaab2,
            0xaab7,
            0xaabe,
            0xaac1,
            0xaaeb,
            0xaaf5,
            0xabe3,
            0xabec,
            0xfb1e,
            0xfe00,
            0xfe20,
            0xff9e,
            0x101fd,
            0x10a01,
            0x10a05,
            0x10a0C,
            0x10a38,
            0x10a3F,
            0x11000,
            0x11001,
            0x11038,
            0x11080,
            0x11082,
            0x110b0,
            0x110b3,
            0x110b7,
            0x110b9,
            0x11100,
            0x11127,
            0x1112c,
            0x11180,
            0x11182,
            0x111b3,
            0x111b6,
            0x111bF,
            0x116ab,
            0x116ac,
            0x116b0,
            0x116b6,
            0x16f51,
            0x16f8f,
            0x1d165,
            0x1d167,
            0x1d16d,
            0x1d17b,
            0x1d185,
            0x1d1aa,
            0x1d242,
            0xe0100
        };
        StringBuilder builder = new StringBuilder();
        var rnd = NonAssertingRandom(Random());
        int numChars = TestUtil.NextInt(rnd, 100 * 1024, 1024 * 1024);
        for (int i = 0; i < numChars;)
        {
            builder.Append(WordBreak_ExtendNumLet_chars[rnd.NextInt(WordBreak_ExtendNumLet_chars.Length)]);
            ++i;
            if (rnd.NextBoolean())
            {
                int numFormatExtendChars = TestUtil.NextInt(rnd, 1, 8);
                for (int j = 0; j < numFormatExtendChars; ++j)
                {
                    int codepoint;
                    if (rnd.NextBoolean())
                    {
                        codepoint = WordBreak_Format_chars[rnd.NextInt(WordBreak_Format_chars.Length)];
                    }
                    else
                    {
                        codepoint = WordBreak_Extend_chars[rnd.NextInt(WordBreak_Extend_chars.Length)];
                    }

                    char[] chars = Character.ToChars(codepoint);
                    builder.Append(chars);
                    i += chars.Length;
                }
            }
        }

        StandardTokenizer ts = new StandardTokenizer();
        ts.SetReader(new System.IO.StringReader(builder.ToString()));
        ts.Reset();
        while (ts.IncrementToken())
        {
        }

        ts.End();
        ts.Dispose();
        int newBufferSize = TestUtil.NextInt(Random(), 200, 8192);
        // try a different buffer size
        ts.SetMaxTokenLength(newBufferSize);
        ts.SetReader(new System.IO.StringReader(builder.ToString()));
        ts.Reset();
        while (ts.IncrementToken())
        {
        }

        ts.End();
        ts.Dispose();
    }

    public virtual void TestHugeDoc()
    {
        StringBuilder sb = new StringBuilder();
        char[] whitespace = new char[4094];
        DummyArrays.Fill(whitespace, ' ');
        sb.Append(whitespace);
        sb.Append("testing 1234");
        string input = sb.ToString();
        StandardTokenizer tokenizer = new StandardTokenizer();
        tokenizer.SetReader(new System.IO.StringReader(input));
        BaseTokenStreamTestCase.AssertTokenStreamContents(tokenizer, new string[] { "testing", "1234" });
    }

    public virtual void TestLoneTrailingHighSurrogate()
    {
        StandardTokenizer tokenizer = new StandardTokenizer();
        tokenizer.SetReader(new System.IO.StringReader("hello world\uD83D"));
        BaseTokenStreamTestCase.AssertTokenStreamContents(tokenizer, new string[] { "hello", "world" });
    }

    /// <summary>
    /// The scanner must not lose or split anything when its reader hands out one char at a time.
    /// </summary>
    public virtual void TestSurrogatesWithOneCharReads()
    {
        string input = "hello wor\uD83D\uDE00ld \uD83D\uDE00\uD83D\uDE00 \uD83D end\uD83D";
        foreach (int maxTokenLength in new int[] { 2, 3, 4, 5, StandardAnalyzer.DEFAULT_MAX_TOKEN_LENGTH })
        {
            StandardTokenizer expected = new StandardTokenizer();
            expected.SetMaxTokenLength(maxTokenLength);
            expected.SetReader(new System.IO.StringReader(input));
            IList<string> expectedTerms = new List<string>();
            CharTermAttribute termAtt = expected.GetAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            expected.Reset();
            while (expected.IncrementToken())
            {
                expectedTerms.Add(termAtt.ToString());
            }

            expected.End();
            expected.Dispose();
            AssertTrue(expectedTerms.ToString(), String.Join("", expectedTerms).EndsWith("end"));

            StandardTokenizer tokenizer = new StandardTokenizer();
            tokenizer.SetMaxTokenLength(maxTokenLength);
            tokenizer.SetReader(new AnonymousFilterReader(input));
            BaseTokenStreamTestCase.AssertTokenStreamContents(tokenizer, expectedTerms.ToArray());
        }
    }

    private sealed class AnonymousFilterReader(string input) : System.IO.StringReader(input)
    {
        public override int Read(char[] cbuf, int off, int len)
        {
            return base.Read(cbuf, off, Math.Min(len, 1));
        }
    }

    private Analyzer a;
    public TestStandardAnalyzer()
    {
        base.SetUp();
        a = new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new StandardTokenizer(NewAttributeFactory());
            return new TokenStreamComponents(tokenizer);
        }
    }

    public override void Dispose()
    {
        a.Dispose();
        base.Dispose();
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
    /// Multiple consecutive chars in \p{WB:MidLetter}, \p{WB:MidNumLet}, and/or \p{MidNum} should
    /// trigger a token split.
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
        Analyzer analyzer = new StandardAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }

    /// <summary>
    /// blast some random large strings through the analyzer
    /// </summary>
    public virtual void TestRandomHugeStrings()
    {
        Analyzer analyzer = new StandardAnalyzer();
        CheckRandomData(Random(), analyzer, 20 * RANDOM_MULTIPLIER, 8192);
        analyzer.Dispose();
    }

    // Adds random graph after:
    public virtual void TestRandomHugeStringsGraphAfter()
    {
        Random random = Random();
        Analyzer analyzer = new AnonymousAnalyzer1();
        CheckRandomData(random, analyzer, 20 * RANDOM_MULTIPLIER, 8192);
        analyzer.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new StandardTokenizer(NewAttributeFactory());
            TokenStream tokenStream = new MockGraphTokenFilter(Random(), tokenizer);
            return new TokenStreamComponents(tokenizer, tokenStream);
        }
    }

    public virtual void TestNormalize()
    {
        Analyzer a = new StandardAnalyzer();
        AssertEquals(new BytesRef("\"\\à3[]()! cz@"), a.Normalize("dummy", "\"\\À3[]()! Cz@"));
    }

    public virtual void TestMaxTokenLengthDefault()
    {
        StandardAnalyzer a = new StandardAnalyzer();
        // exact max length:
        string bString = "b".Repeat(StandardAnalyzer.DEFAULT_MAX_TOKEN_LENGTH);
        // first bString is exact max default length; next one is 1 too long
        string input = "x " + bString + " " + bString + "b";
        AssertAnalyzesTo(a, input, new string[] { "x", bString, bString, "b" });
        a.Dispose();
    }

    public virtual void TestMaxTokenLengthNonDefault()
    {
        StandardAnalyzer a = new StandardAnalyzer();
        a.SetMaxTokenLength(5);
        AssertAnalyzesTo(a, "ab cd toolong xy z", new string[] { "ab", "cd", "toolo", "ng", "xy", "z" });
        a.Dispose();
    }

    public virtual void TestSplitSurrogatePairWithSpoonFeedReader()
    {
        // U+D800 U+DF00 = U+10300 = 𐌀 (OLD ITALIC LETTER A)
        string text = "12345678𐌀";
        // Collect tokens with normal reader
        StandardAnalyzer a = new StandardAnalyzer();
        TokenStream ts = a.TokenStream("dummy", text);
        IList<string> tokens = new List<string>();
        CharTermAttribute termAtt = ts.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        ts.Reset();
        while (ts.IncrementToken())
        {
            tokens.Add(termAtt.ToString());
        }

        ts.End();
        ts.Dispose();
        // Tokens from a spoon-feed reader should be the same as from a normal reader
        // The 9th char is a high surrogate, so the 9-max-chars spoon-feed reader will split the
        // surrogate pair at a read boundary
        System.IO.TextReader reader = new SpoonFeedMaxCharsReaderWrapper(9, new System.IO.StringReader(text));
        ts = a.TokenStream("dummy", reader);
        termAtt = ts.AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        ts.Reset();
        for (int tokenNum = 0; ts.IncrementToken(); ++tokenNum)
        {
            AssertEquals("token #" + tokenNum + " mismatch: ", termAtt.ToString(), tokens[tokenNum]);
        }

        ts.End();
        ts.Dispose();
    }
}

internal class SpoonFeedMaxCharsReaderWrapper : System.IO.TextReader, IDisposable
{
    private readonly System.IO.TextReader @in;
    private readonly int maxChars;
    public SpoonFeedMaxCharsReaderWrapper(int maxChars, System.IO.TextReader @in)
    {
        this.@in = @in;
        this.maxChars = maxChars;
    }

    public new /*override*/ void Dispose()
    {
        @in.Dispose();
    }

    public override int Read()
    {
        return @in.Read();
    }

    /// <summary>
    /// Returns the configured number of chars if available
    /// </summary>
    public override int Read(char[] cbuf, int off, int len)
    {
        return @in.Read(cbuf, off, Math.Min(maxChars, len));
    }
}
