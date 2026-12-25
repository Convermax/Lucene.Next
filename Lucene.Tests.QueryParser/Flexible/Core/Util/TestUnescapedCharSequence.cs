using Lucene.Tests.Util;

namespace Lucene.QueryParsers.Flexible.Core.Util;

public class TestUnescapedCharSequence : LuceneTestCase
{
    private static readonly char[] wildcardChars = new[]
    {
        '*',
        '?'
    };
    public virtual void TestToStringEscaped()
    {
        char[] chars = new[]
        {
            'a',
            'b',
            'c',
            '\\',
            'e'
        };
        bool[] wasEscaped = new[]
        {
            false,
            true,
            true,
            false,
            false
        };
        UnescapedCharSequence sequence = new UnescapedCharSequence(chars, wasEscaped, 0, chars.Length);
        AssertEquals("a\\b\\c\\\\e", sequence.ToStringEscaped());
        AssertFalse(sequence.WasEscaped(0));
        AssertTrue(sequence.WasEscaped(1));
    }

    public virtual void TestToStringEscapedWithEnabledChars()
    {
        char[] chars = new[]
        {
            'a',
            'b',
            'c',
            '?',
            '*'
        };
        bool[] wasEscaped = new[]
        {
            true,
            true,
            true,
            true,
            true
        };
        UnescapedCharSequence sequence = new UnescapedCharSequence(chars, wasEscaped, 0, chars.Length);
        AssertEquals("abc\\?\\*", sequence.ToStringEscaped(wildcardChars));
    }

    public virtual void TestSubSequence()
    {
        UnescapedCharSequence sequence = new UnescapedCharSequence(CharBuffer.Wrap("abcdef"));
        AssertEquals("bc", sequence.Subsequence(1, 2).ToString());
    }

    public virtual void TestToLowerCase()
    {
        UnescapedCharSequence sequence = new UnescapedCharSequence(CharBuffer.Wrap("ABC"));
        AssertEquals("abc", UnescapedCharSequence.ToLowerCase(sequence, Locale.Default).ToString());
        AssertFalse(sequence.WasEscaped(0));
        AssertFalse(sequence.WasEscaped(1));
        AssertFalse(sequence.WasEscaped(2));
    }
}
