using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;

namespace Lucene.Analysis.Th;

/// <summary>
/// Test case for <see cref="ThaiNormalizer"/> and <see cref="ThaiNormalizationFilter"/>.
/// </summary>
public class TestThaiNormalizer : BaseTokenStreamTestCase
{
    public virtual void TestDoubleSaraE()
    {
        // Two Sara E (U+0E40 U+0E40) should become Sara Ae (U+0E41)
        Check("\u0E40\u0E40\u0E1B\u0E25\u0E01", "\u0E41\u0E1B\u0E25\u0E01"); // เเปลก -> แปลก
    }

    public virtual void TestSaraAmDecomposition()
    {
        // Nikhahit (U+0E4D) + Sara Aa (U+0E32) -> Sara Am (U+0E33)
        Check("\u0E17\u0E4D\u0E32\u0E07\u0E32\u0E19", "\u0E17\u0E33\u0E07\u0E32\u0E19"); // ทํางาน -> ทำงาน

        // Nikhahit + Tone (U+0E49) + Sara Aa -> Tone + Sara Am
        Check("\u0E19\u0E4D\u0E49\u0E32", "\u0E19\u0E49\u0E33"); // นํ้า -> น้ำ

        // Tone + Nikhahit + Sara Aa -> Tone + Sara Am
        Check("\u0E19\u0E49\u0E4D\u0E32", "\u0E19\u0E49\u0E33"); // น้ำ
    }

    public virtual void TestSaraAmWithFollowedTone()
    {
        // Sara Am followed by Tone mark -> Tone mark + Sara Am
        Check("\u0E19\u0E33\u0E49", "\u0E19\u0E49\u0E33");
    }

    public virtual void TestReorderToneAndAboveVowel()
    {
        // Tone mark before Above Vowel (Mai Tho before Sara I) -> Sara I before Mai Tho
        Check("\u0E01\u0E49\u0E34", "\u0E01\u0E34\u0E49"); // ก้ิ -> กิ้
    }

    public virtual void TestDuplicateVowelsAndTones()
    {
        // Duplicate Sara Ii
        Check("\u0E14\u0E35\u0E35", "\u0E14\u0E35"); // ดีี -> ดี
        // Duplicate Mai Tho
        Check("\u0E41\u0E21\u0E49\u0E49", "\u0E41\u0E21\u0E49"); // แม้้ -> แม้
        // Duplicate Sara Aa
        Check("\u0E19\u0E32\u0E32", "\u0E19\u0E32"); // นาา -> นา
    }

    public virtual void TestConsecutiveDifferentTones()
    {
        // When multiple different tone marks are typed, keep the last one
        Check("\u0E44\u0E21\u0E48\u0E49", "\u0E44\u0E21\u0E49"); // ไม่้ -> ไม้
    }

    public virtual void TestZeroWidthCharacters()
    {
        Check("\u0E20\u0E32\u0E29\u0E32\u200B\u0E44\u0E17\u0E22", "\u0E20\u0E32\u0E29\u0E32\u0E44\u0E17\u0E22");
        Check("\u0E20\u0E32\u0E29\u0E32\u200C\u0E44\u0E17\u0E22", "\u0E20\u0E32\u0E29\u0E32\u0E44\u0E17\u0E22");
    }

    public virtual void TestLakkhangyao()
    {
        // Preceded by Ru: preserve
        Check("\u0E24\u0E45", "\u0E24\u0E45");
        // Not preceded by Ru or Lu: normalize to Sara Aa
        Check("\u0E01\u0E45", "\u0E01\u0E32");
    }

    public virtual void TestDanglingMark()
    {
        // Leading dangling tone mark without consonant
        Check("\u0E49\u0E01\u0E32", "\u0E01\u0E32");
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new ThaiNormalizationFilter(tokenizer));
        }
    }

    private void Check(string input, string output)
    {
        Tokenizer tokenizer = WhitespaceMockTokenizer(input);
        TokenFilter tf = new ThaiNormalizationFilter(tokenizer);
        AssertTokenStreamContents(tf, new string[] { output });
    }
}
