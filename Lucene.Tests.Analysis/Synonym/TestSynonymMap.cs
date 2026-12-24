using J2N;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Analysis.Synonym;

public class TestSynonymMap : LuceneTestCase
{
    public virtual void TestCompareCodePointsMatchesUTF8Order()
    {
        int numStrings = AtLeast(1000);
        BytesRef[] utf8 = new BytesRef[numStrings];
        CharsRef[] utf16 = new CharsRef[numStrings];

        for (int i = 0; i < numStrings; i++)
        {
            string s = TestUtil.RandomUnicodeString(Random());
            utf8[i] = new BytesRef(s);
            utf16[i] = new CharsRef(s);
        }

        DummyArrays.Sort(utf8);
        DummyArrays.Sort(utf16, Comparer<CharsRef>.Create(SynonymMap.Builder.CompareCodePoints));

        for (int i = 0; i < numStrings; i++)
        {
            AssertEquals(utf8[i].Utf8ToString(), utf16[i].ToString());
        }
    }

    public virtual void TestSupplementaryCharsSortAfterHighBMP()
    {
        // U+FFFD is a single char above the surrogate range; U+10000 is a surrogate pair.
        CharsRef bmp = new CharsRef("\uFFFD");
        CharsRef supplementary = new CharsRef("\uD800\uDC00");
        AssertTrue(SynonymMap.Builder.CompareCodePoints(bmp, supplementary) < 0);
        AssertTrue(SynonymMap.Builder.CompareCodePoints(supplementary, bmp) > 0);
    }

    public virtual void TestPrefixAndEquality()
    {
        AssertEquals(0, SynonymMap.Builder.CompareCodePoints(new CharsRef("abc"), new CharsRef("abc")));
        AssertTrue(SynonymMap.Builder.CompareCodePoints(new CharsRef("ab"), new CharsRef("abc")) < 0);
        AssertTrue(SynonymMap.Builder.CompareCodePoints(new CharsRef("abc"), new CharsRef("ab")) > 0);
        AssertEquals(0, SynonymMap.Builder.CompareCodePoints(new CharsRef(""), new CharsRef("")));
    }

    public virtual void TestRespectsOffsetAndLength()
    {
        CharsRef a = new CharsRef("xx\uD800\uDC00yy".ToCharArray(), 2, 2);
        CharsRef b = new CharsRef("zzz\uFFFDz".ToCharArray(), 3, 1);
        AssertTrue(SynonymMap.Builder.CompareCodePoints(a, b) > 0);
    }
}
