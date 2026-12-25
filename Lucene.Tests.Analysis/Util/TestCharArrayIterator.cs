using Lucene.Tests.Util;

namespace Lucene.Analysis.Util;

public class TestCharArrayIterator : LuceneTestCase
{
    public virtual void TestWordInstance()
    {
        DoTests(CharArrayIterator.NewWordInstance());
    }

    public virtual void TestConsumeWordInstance()
    {
        // we use the default locale, as it's randomized by LuceneTestCase
        BreakIterator bi = BreakIterator.GetWordInstance(Locale.Default);
        CharArrayIterator ci = CharArrayIterator.NewWordInstance();
        for (int i = 0; i < 10000; i++)
        {
            char[] text = TestUtil.RandomUnicodeString(Random()).ToCharArray();
            ci.SetText(text, 0, text.Length);
            Consume(bi, ci);
        }
    }

    public virtual void TestSentenceInstance()
    {
        DoTests(CharArrayIterator.NewSentenceInstance());
    }

    public virtual void TestConsumeSentenceInstance()
    {
        // we use the default locale, as it's randomized by LuceneTestCase
        BreakIterator bi = BreakIterator.GetSentenceInstance(Locale.Default);
        CharArrayIterator ci = CharArrayIterator.NewSentenceInstance();
        for (int i = 0; i < 10000; i++)
        {
            char[] text = TestUtil.RandomUnicodeString(Random()).ToCharArray();
            ci.SetText(text, 0, text.Length);
            Consume(bi, ci);
        }
    }

    private void DoTests(CharArrayIterator ci)
    {
        // basics
        ci.SetText("testing".ToCharArray(), 0, "testing".Length);
        AssertEquals(0, ci.BeginIndex);
        AssertEquals(7, ci.EndIndex);
        AssertEquals(0, ci.Index);
        AssertEquals('t', ci.Current);
        AssertEquals('e', ci.Next());
        AssertEquals('g', ci.Last());
        AssertEquals('n', ci.Previous());
        AssertEquals('t', ci.First());
        AssertEquals(CharacterIterator.Done, ci.Previous());
        // first()
        ci.SetText("testing".ToCharArray(), 0, "testing".Length);
        ci.Next();
        // Sets the position to BeginIndex and returns the character at that position.
        AssertEquals('t', ci.First());
        AssertEquals(ci.BeginIndex, ci.Index);
        // or DONE if the text is empty
        ci.SetText(new char[] { }, 0, 0);
        AssertEquals(CharacterIterator.Done, ci.First());
        // last()
        ci.SetText("testing".ToCharArray(), 0, "testing".Length);
        // Sets the position to EndIndex-1 (EndIndex if the text is empty)
        // and returns the character at that position.
        AssertEquals('g', ci.Last());
        AssertEquals(ci.Index, ci.EndIndex - 1);
        // or DONE if the text is empty
        ci.SetText(new char[] { }, 0, 0);
        AssertEquals(CharacterIterator.Done, ci.Last());
        AssertEquals(ci.EndIndex, ci.Index);
        // current()
        // Gets the character at the current position (as returned by Index).
        ci.SetText("testing".ToCharArray(), 0, "testing".Length);
        AssertEquals('t', ci.Current);
        ci.Last();
        ci.Next();
        // or DONE if the current position is off the end of the text.
        AssertEquals(CharacterIterator.Done, ci.Current);
        // next()
        ci.SetText("te".ToCharArray(), 0, 2);
        // Increments the iterator's index by one and returns the character at the new index.
        AssertEquals('e', ci.Next());
        AssertEquals(1, ci.Index);
        // or DONE if the new position is off the end of the text range.
        AssertEquals(CharacterIterator.Done, ci.Next());
        AssertEquals(ci.EndIndex, ci.Index);
        // setIndex()
        ci.SetText("test".ToCharArray(), 0, "test".Length);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            ci.SetIndex(5);
        });
        // clone()
        char[] text = "testing".ToCharArray();
        ci.SetText(text, 0, text.Length);
        ci.Next();
        CharArrayIterator ci2 = ci.Clone();
        AssertEquals(ci.Index, ci2.Index);
        AssertEquals(ci.Next(), ci2.Next());
        AssertEquals(ci.Last(), ci2.Last());
    }

    private void Consume(BreakIterator bi, CharacterIterator ci)
    {
        bi.SetText(ci);
        while (bi.Next() != BreakIterator.Done)
        {
        }
    }
}
