using Lucene.Analysis;
using Lucene.Search;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Core;
public class TestDecimalDigitFilter : BaseTokenStreamTestCase
{
    private Analyzer tokenized;
    private Analyzer keyword;
    private static SparseFixedBitSet DECIMAL_DIGIT_CODEPOINTS;
    public TestDecimalDigitFilter()
    {
        DECIMAL_DIGIT_CODEPOINTS = new SparseFixedBitSet(Character.MaxCodePoint);
        for (int codepoint = Character.MinCodePoint; codepoint < Character.MaxCodePoint; codepoint++)
        {
            if (Character.IsDigit(codepoint))
            {
                DECIMAL_DIGIT_CODEPOINTS.Set(codepoint);
            }
        }

        if (Asserts.Enabled && !(0 < DECIMAL_DIGIT_CODEPOINTS.Cardinality()))
            throw new InvalidOperationException("0<DECIMAL_DIGIT_CODEPOINTS.Cardinality()");
    }

    public void Destroy_DECIMAL_DIGIT_CODEPOINTS()
    {
        DECIMAL_DIGIT_CODEPOINTS = null;
    }

    public override void SetUp()
    {
        base.SetUp();
        tokenized = new AnonymousAnalyzer();
        keyword = new AnonymousAnalyzer1();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new DecimalDigitFilter(tokenizer));
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new DecimalDigitFilter(tokenizer));
        }
    }

    public override void Dispose()
    {
        Destroy_DECIMAL_DIGIT_CODEPOINTS();
        tokenized.Dispose();
        keyword.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// test that digits are normalized
    /// </summary>
    public virtual void TestSimple()
    {
        CheckOneTerm(tokenized, "١٢٣٤", "1234");
    }

    /// <summary>
    /// test that double struck digits are normalized
    /// </summary>
    public virtual void TestDoubleStruck()
    {
        // MATHEMATICAL DOUBLE-STRUCK DIGIT ... 1, 9, 8, 4
        string input = "𝟙 𝟡 𝟠 𝟜";
        string expected = "1 9 8 4";
        CheckOneTerm(keyword, input, expected);
        CheckOneTerm(keyword, input.ReplaceAll("\\s", ""), expected.ReplaceAll("\\s", ""));
    }

    /// <summary>
    /// test sequences of digits mixed with other random simple string data
    /// </summary>
    public virtual void TestRandomSequences()
    {
        // test numIters random strings containing a sequence of numDigits codepoints
        int numIters = AtLeast(5);
        for (int iter = 0; iter < numIters; iter++)
        {
            int numDigits = AtLeast(20);
            StringBuilder expected = new StringBuilder();
            StringBuilder actual = new StringBuilder();
            for (int digitCounter = 0; digitCounter < numDigits; digitCounter++)
            {
                // increased odds of 0 length random string prefix
                string prefix = Random().NextBoolean() ? "" : TestUtil.RandomSimpleString(Random());
                expected.Append(prefix);
                actual.Append(prefix);
                int codepoint = GetRandomDecimalDigit(Random());
                int value = (int)Rune.GetNumericValue(new Rune(codepoint));
                if (Asserts.Enabled && !(value >= 0 && value <= 9))
                    throw new InvalidOperationException("value>=0&&value<=9");
                expected.Append(Convert.ToString(value));
                actual.AppendCodePoint(codepoint);
            }

            // occasional suffix, increased odds of 0 length random string
            string suffix = Random().NextBoolean() ? "" : TestUtil.RandomSimpleString(Random());
            expected.Append(suffix);
            actual.Append(suffix);
            CheckOneTerm(keyword, actual.ToString(), expected.ToString());
        }
    }

    /// <summary>
    /// test each individual digit in different locations of strings.
    /// </summary>
    public virtual void TestRandom()
    {
        // sanity check
        int numCodePointsChecked = 0;
        for (int codepoint = DECIMAL_DIGIT_CODEPOINTS.NextSetBit(0); codepoint != DocIdSetIterator.NO_MORE_DOCS; codepoint = DECIMAL_DIGIT_CODEPOINTS.NextSetBit(codepoint + 1))
        {
            if (Asserts.Enabled && !(Character.IsDigit(codepoint)))
                throw new InvalidOperationException("Character.IsDigit(codepoint)");
            // add some a-z before/after the string
            string prefix = TestUtil.RandomSimpleString(Random());
            string suffix = TestUtil.RandomSimpleString(Random());
            StringBuilder expected = new StringBuilder();
            expected.Append(prefix);
            int value = (int)Rune.GetNumericValue(new Rune(codepoint));
            if (Asserts.Enabled && !(value >= 0 && value <= 9))
                throw new InvalidOperationException("value>=0&&value<=9");
            expected.Append(Convert.ToString(value));
            expected.Append(suffix);
            StringBuilder actual = new StringBuilder();
            actual.Append(prefix);
            actual.AppendCodePoint(codepoint);
            actual.Append(suffix);
            CheckOneTerm(keyword, actual.ToString(), expected.ToString());
            numCodePointsChecked++;
        }

        if (Asserts.Enabled && !(DECIMAL_DIGIT_CODEPOINTS.Cardinality() == numCodePointsChecked))
            throw new InvalidOperationException("DECIMAL_DIGIT_CODEPOINTS.Cardinality()==numCodePointsChecked");
    }

    /// <summary>
    /// check the filter is a no-op for the empty string term
    /// </summary>
    public virtual void TestEmptyTerm()
    {
        CheckOneTerm(keyword, "", "");
    }

    /// <summary>
    /// blast some random strings through the filter
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CheckRandomData(Random(), tokenized, 200 * RANDOM_MULTIPLIER);
    }

    /// <summary>
    /// returns a pseudo-random codepoint which is a Decimal Digit
    /// </summary>
    public static int GetRandomDecimalDigit(Random r)
    {
        int approx = TestUtil.NextInt(r, 0, DECIMAL_DIGIT_CODEPOINTS.Length() - 1);
        if (DECIMAL_DIGIT_CODEPOINTS[approx])
        {
            // lucky guess
            if (Asserts.Enabled && !(Character.IsDigit(approx)))
                throw new InvalidOperationException("Character.IsDigit(approx)");
            return approx;
        }

        // seek up and down for closest set bit
        int lower = DECIMAL_DIGIT_CODEPOINTS.PrevSetBit(approx);
        int higher = DECIMAL_DIGIT_CODEPOINTS.NextSetBit(approx);
        // sanity check edge cases
        if (lower < 0)
        {
            if (Asserts.Enabled && !(higher != DocIdSetIterator.NO_MORE_DOCS))
                throw new InvalidOperationException("higher!=DocIdSetIterator.NO_MORE_DOCS");
            if (Asserts.Enabled && !(Character.IsDigit(higher)))
                throw new InvalidOperationException("Character.IsDigit(higher)");
            return higher;
        }

        if (higher == DocIdSetIterator.NO_MORE_DOCS)
        {
            if (Asserts.Enabled && !(0 <= lower))
                throw new InvalidOperationException("0<=lower");
            if (Asserts.Enabled && !(Character.IsDigit(lower)))
                throw new InvalidOperationException("Character.IsDigit(lower)");
            return lower;
        }

        // which is closer?
        int cmp = (approx - lower).CompareTo(higher - approx);
        if (0 == cmp)
        {
            // dead even, flip a coin
            int subresult = Random().NextBoolean() ? lower : higher;
            if (Asserts.Enabled && !(Character.IsDigit(subresult)))
                throw new InvalidOperationException("Character.IsDigit(subresult)");
            return subresult;
        }

        int result = (cmp < 0) ? lower : higher;
        if (Asserts.Enabled && !(Character.IsDigit(result)))
            throw new InvalidOperationException("Character.IsDigit(result)");
        return result;
    }
}