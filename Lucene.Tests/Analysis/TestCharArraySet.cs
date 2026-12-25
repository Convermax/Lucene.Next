using System.Text;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Analysis;

public class TestCharArraySet : LuceneTestCase
{
    internal static readonly string[] TestStopWords = new[]
    {
        "a",
        "an",
        "and",
        "are",
        "as",
        "at",
        "be",
        "but",
        "by",
        "for",
        "if",
        "in",
        "into",
        "is",
        "it",
        "no",
        "not",
        "of",
        "on",
        "or",
        "such",
        "that",
        "the",
        "their",
        "then",
        "there",
        "these",
        "they",
        "this",
        "to",
        "was",
        "will",
        "with"
    };
    public virtual void TestRehash()
    {
        CharArraySet cas = new CharArraySet(0, true);
        foreach (string stopWord in TestStopWords)
        {
            cas.Add(stopWord);
        }

        AssertEquals(TestStopWords.Length, cas.Count);
        foreach (string testStopWord in TestStopWords)
        {
            AssertTrue(cas.Contains(testStopWord));
        }
    }

    public virtual void TestNonZeroOffset()
    {
        string[] words = new[]
        {
            "Hello",
            "World",
            "this",
            "is",
            "a",
            "test"
        };
        char[] findme = "xthisy".ToCharArray();
        CharArraySet set = new CharArraySet(10, true);
        set.AddAll(Arrays.AsList(words));
        AssertTrue(set.Contains(findme, 1, 4));
        AssertTrue(set.Contains(new string(findme, 1, 4)));
        // test unmodifiable
        set = CharArraySet.UnmodifiableSet(set);
        AssertTrue(set.Contains(findme, 1, 4));
        AssertTrue(set.Contains(new string(findme, 1, 4)));
    }

    [SuppressForbidden(reason: "Explicitly checking new Integers")]
    public virtual void TestObjectContains()
    {
        CharArraySet set = new CharArraySet(10, true);
        int val = 1;
        set.Add(val);
        AssertTrue(set.Contains(val));
        AssertTrue(set.Contains("1"));
        AssertTrue(set.Contains(new char[] { '1' }));
        // test unmodifiable
        set = CharArraySet.UnmodifiableSet(set);
        AssertTrue(set.Contains(val));
        AssertTrue(set.Contains("1"));
        AssertTrue(set.Contains(new char[] { '1' }));
    }

    public virtual void TestClear()
    {
        CharArraySet set = new CharArraySet(10, true);
        set.AddAll(Arrays.AsList(TestStopWords));
        AssertEquals("Not all words added", TestStopWords.Length, set.Count);
        set.Clear();
        AssertEquals("not empty", 0, set.Count);
        foreach (string testStopWord in TestStopWords)
        {
            AssertFalse(set.Contains(testStopWord));
        }

        set.AddAll(Arrays.AsList(TestStopWords));
        AssertEquals("Not all words added", TestStopWords.Length, set.Count);
        foreach (string testStopWord in TestStopWords)
        {
            AssertTrue(set.Contains(testStopWord));
        }
    }

    // TODO: break this up into simpler test methods, vs "telling a story"
    public virtual void TestModifyOnUnmodifiable()
    {
        CharArraySet set = new CharArraySet(10, true);
        set.AddAll(Arrays.AsList(TestStopWords));
        int size = set.Count();
        CharArraySet unmodifiableSet = CharArraySet.UnmodifiableSet(set);
        AssertEquals("Set size changed due to unmodifiableSet call", size, unmodifiableSet.Count);
        string NOT_IN_SET = "SirGallahad";
        AssertFalse("Test String already exists in set", unmodifiableSet.Contains(NOT_IN_SET));
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => unmodifiableSet.Add(NOT_IN_SET.ToCharArray()));
        AssertFalse("Test String has been added to unmodifiable set", unmodifiableSet.Contains(NOT_IN_SET));
        AssertEquals("Size of unmodifiable set has changed", size, unmodifiableSet.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => unmodifiableSet.Add(NOT_IN_SET));
        AssertFalse("Test String has been added to unmodifiable set", unmodifiableSet.Contains(NOT_IN_SET));
        AssertEquals("Size of unmodifiable set has changed", size, unmodifiableSet.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => unmodifiableSet.Add(new StringBuilder(NOT_IN_SET)));
        AssertFalse("Test String has been added to unmodifiable set", unmodifiableSet.Contains(NOT_IN_SET));
        AssertEquals("Size of unmodifiable set has changed", size, unmodifiableSet.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), unmodifiableSet.Clear);
        AssertFalse("Changed unmodifiable set", unmodifiableSet.Contains(NOT_IN_SET));
        AssertEquals("Size of unmodifiable set has changed", size, unmodifiableSet.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => unmodifiableSet.Add((object)NOT_IN_SET));
        AssertFalse("Test String has been added to unmodifiable set", unmodifiableSet.Contains(NOT_IN_SET));
        AssertEquals("Size of unmodifiable set has changed", size, unmodifiableSet.Count);
        // This test was changed in 3.1, as a contains() call on the given Collection using the
        // "correct" iterator's
        // current key (now a char[]) on a Set<String> would not hit any element of the CAS and therefor
        // never call
        // remove() on the iterator
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => unmodifiableSet.RemoveAll(new CharArraySet(Arrays.AsList(TestStopWords), true)));
        AssertEquals("Size of unmodifiable set has changed", size, unmodifiableSet.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => unmodifiableSet.RetainAll(new CharArraySet(Arrays.AsList(NOT_IN_SET), true)));
        AssertEquals("Size of unmodifiable set has changed", size, unmodifiableSet.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => unmodifiableSet.AddAll(Arrays.AsList(NOT_IN_SET)));
        AssertFalse("Test String has been added to unmodifiable set", unmodifiableSet.Contains(NOT_IN_SET));
        foreach (string testStopWord in TestStopWords)
        {
            AssertTrue(set.Contains(testStopWord));
            AssertTrue(unmodifiableSet.Contains(testStopWord));
        }
    }

    public virtual void TestUnmodifiableSet()
    {
        CharArraySet set = new CharArraySet(10, true);
        set.AddAll(Arrays.AsList(TestStopWords));
        set.Add(1);
        int size = set.Count();
        set = CharArraySet.UnmodifiableSet(set);
        AssertEquals("Set size changed due to unmodifiableSet call", size, set.Count);
        foreach (string stopword in TestStopWords)
        {
            AssertTrue(set.Contains(stopword));
        }

        AssertTrue(set.Contains(1));
        AssertTrue(set.Contains("1"));
        AssertTrue(set.Contains(new char[] { '1' }));
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), () => CharArraySet.UnmodifiableSet(null));
    }

    public virtual void TestSupplementaryChars()
    {
        string missing = "Term {0} is missing in the set";
        string falsePos = "Term {0} is in the set but shouldn't";
        // for reference see
        // http://unicode.org/cldr/utility/list-unicodeset.jsp?a=[[%3ACase_Sensitive%3DTrue%3A]%26[^[\u0000-\uFFFF]]]&esc=on
        string[] upperArr = new string[]
        {
            "Abc𐐜",
            "𐐜𐐜CDE",
            "A𐐜B"
        };
        string[] lowerArr = new string[]
        {
            "abc𐑄",
            "𐑄𐑄cde",
            "a𐑄b"
        };
        CharArraySet set = new CharArraySet(Arrays.AsList(TestStopWords), true);
        Collections.AddAll(set, upperArr);
        for (int i = 0; i < upperArr.Length; i++)
        {
            AssertTrue(String.Format(Locale.Root, missing, upperArr[i]), set.Contains(upperArr[i]));
            AssertTrue(String.Format(Locale.Root, missing, lowerArr[i]), set.Contains(lowerArr[i]));
        }

        set = new CharArraySet(Arrays.AsList(TestStopWords), false);
        Collections.AddAll(set, upperArr);
        for (int i = 0; i < upperArr.Length; i++)
        {
            AssertTrue(String.Format(Locale.Root, missing, upperArr[i]), set.Contains(upperArr[i]));
            AssertFalse(String.Format(Locale.Root, falsePos, lowerArr[i]), set.Contains(lowerArr[i]));
        }
    }

    public virtual void TestSingleHighSurrogate()
    {
        string missing = "Term {0} is missing in the set";
        string falsePos = "Term {0} is in the set but shouldn't";
        string[] upperArr = new string[]
        {
            "ABC\ud800",
            "ABC\ud800EfG",
            "\ud800EfG",
            "\ud800𐐜B"
        };
        string[] lowerArr = new string[]
        {
            "abc\ud800",
            "abc\ud800efg",
            "\ud800efg",
            "\ud800𐑄b"
        };
        CharArraySet set = new CharArraySet(Arrays.AsList(TestStopWords), true);
        Collections.AddAll(set, upperArr);
        for (int i = 0; i < upperArr.Length; i++)
        {
            AssertTrue(String.Format(Locale.Root, missing, upperArr[i]), set.Contains(upperArr[i]));
            AssertTrue(String.Format(Locale.Root, missing, lowerArr[i]), set.Contains(lowerArr[i]));
        }

        set = new CharArraySet(Arrays.AsList(TestStopWords), false);
        Collections.AddAll(set, upperArr);
        for (int i = 0; i < upperArr.Length; i++)
        {
            AssertTrue(String.Format(Locale.Root, missing, upperArr[i]), set.Contains(upperArr[i]));
            AssertFalse(String.Format(Locale.Root, falsePos, upperArr[i]), set.Contains(lowerArr[i]));
        }
    }

    public virtual void TestCopyCharArraySetBWCompat()
    {
        CharArraySet setIgnoreCase = new CharArraySet(10, true);
        CharArraySet setCaseSensitive = new CharArraySet(10, false);
        IList<string> stopwords = Arrays.AsList(TestStopWords);
        IList<string> stopwordsUpper = new List<string>();
        foreach (string @string in stopwords)
        {
            stopwordsUpper.Add(@string.ToUpperCase(Locale.Root));
        }

        setIgnoreCase.AddAll(Arrays.AsList(TestStopWords));
        setIgnoreCase.Add(1);
        setCaseSensitive.AddAll(Arrays.AsList(TestStopWords));
        setCaseSensitive.Add(1);
        CharArraySet copy = CharArraySet.Copy(setIgnoreCase);
        CharArraySet copyCaseSens = CharArraySet.Copy(setCaseSensitive);
        AssertEquals(setIgnoreCase.Count, copy.Count);
        AssertEquals(setCaseSensitive.Count, copy.Count);
        AssertTrue(copy.ContainsAll(stopwords));
        AssertTrue(copy.ContainsAll(stopwordsUpper));
        AssertTrue(copyCaseSens.ContainsAll(stopwords));
        foreach (string @string in stopwordsUpper)
        {
            AssertFalse(copyCaseSens.Contains(@string));
        }

        // test adding terms to the copy
        IList<string> newWords = new List<string>();
        foreach (string @string in stopwords)
        {
            newWords.Add(@string + "_1");
        }

        copy.AddAll(newWords);
        AssertTrue(copy.ContainsAll(stopwords));
        AssertTrue(copy.ContainsAll(stopwordsUpper));
        AssertTrue(copy.ContainsAll(newWords));
        // new added terms are not in the source set
        foreach (string @string in newWords)
        {
            AssertFalse(setIgnoreCase.Contains(@string));
            AssertFalse(setCaseSensitive.Contains(@string));
        }
    }

    /// <summary>
    /// Test the static #copy() function with a CharArraySet as a source
    /// </summary>
    public virtual void TestCopyCharArraySet()
    {
        CharArraySet setIgnoreCase = new CharArraySet(10, true);
        CharArraySet setCaseSensitive = new CharArraySet(10, false);
        IList<string> stopwords = Arrays.AsList(TestStopWords);
        IList<string> stopwordsUpper = new List<string>();
        foreach (string @string in stopwords)
        {
            stopwordsUpper.Add(@string.ToUpperCase(Locale.Root));
        }

        setIgnoreCase.AddAll(Arrays.AsList(TestStopWords));
        setIgnoreCase.Add(1);
        setCaseSensitive.AddAll(Arrays.AsList(TestStopWords));
        setCaseSensitive.Add(1);
        CharArraySet copy = CharArraySet.Copy(setIgnoreCase);
        CharArraySet copyCaseSens = CharArraySet.Copy(setCaseSensitive);
        AssertEquals(setIgnoreCase.Count, copy.Count);
        AssertEquals(setCaseSensitive.Count, copy.Count);
        AssertTrue(copy.ContainsAll(stopwords));
        AssertTrue(copy.ContainsAll(stopwordsUpper));
        AssertTrue(copyCaseSens.ContainsAll(stopwords));
        foreach (string @string in stopwordsUpper)
        {
            AssertFalse(copyCaseSens.Contains(@string));
        }

        // test adding terms to the copy
        IList<string> newWords = new List<string>();
        foreach (string @string in stopwords)
        {
            newWords.Add(@string + "_1");
        }

        copy.AddAll(newWords);
        AssertTrue(copy.ContainsAll(stopwords));
        AssertTrue(copy.ContainsAll(stopwordsUpper));
        AssertTrue(copy.ContainsAll(newWords));
        // new added terms are not in the source set
        foreach (string @string in newWords)
        {
            AssertFalse(setIgnoreCase.Contains(@string));
            AssertFalse(setCaseSensitive.Contains(@string));
        }
    }

    /// <summary>
    /// Test the static #copy() function with a JDK {@link Set} as a source
    /// </summary>
    public virtual void TestCopyJDKSet()
    {
        IList<string> stopwords = Arrays.AsList(TestStopWords);
        IList<string> stopwordsUpper = new List<string>();
        foreach (string @string in stopwords)
        {
            stopwordsUpper.Add(@string.ToUpperCase(Locale.Root));
        }

        ISet<string> set = new HashSet<string>(Arrays.AsList(TestStopWords));
        CharArraySet copy = CharArraySet.Copy(set);
        AssertEquals(set.Count, copy.Count);
        AssertEquals(set.Count, copy.Count);
        AssertTrue(copy.ContainsAll(stopwords));
        foreach (string @string in stopwordsUpper)
        {
            AssertFalse(copy.Contains(@string));
        }

        IList<string> newWords = new List<string>();
        foreach (string @string in stopwords)
        {
            newWords.Add(@string + "_1");
        }

        copy.AddAll(newWords);
        AssertTrue(copy.ContainsAll(stopwords));
        AssertTrue(copy.ContainsAll(newWords));
        // new added terms are not in the source set
        foreach (string @string in newWords)
        {
            AssertFalse(set.Contains(@string));
        }
    }

    /// <summary>
    /// Tests a special case of {@link CharArraySet#copy(Set)} where the set to copy is the {@link
    /// CharArraySet#EmptySet}
    /// </summary>
    public virtual void TestCopyEmptySet()
    {
        AssertSame(CharArraySet.EmptySet, CharArraySet.Copy(CharArraySet.EmptySet));
    }

    /// <summary>
    /// Smoketests the static empty set
    /// </summary>
    public virtual void TestEmptySet()
    {
        AssertEquals(0, CharArraySet.EmptySet.Count);
        AssertTrue(CharArraySet.EmptySet.IsEmpty());
        foreach (string stopword in TestStopWords)
        {
            AssertFalse(CharArraySet.EmptySet.Contains(stopword));
        }

        AssertFalse(CharArraySet.EmptySet.Contains("foo"));
        AssertFalse(CharArraySet.EmptySet.Contains((object)"foo"));
        AssertFalse(CharArraySet.EmptySet.Contains("foo".ToCharArray()));
        AssertFalse(CharArraySet.EmptySet.Contains("foo".ToCharArray(), 0, 3));
    }

    /// <summary>
    /// Test for NPE
    /// </summary>
    public virtual void TestContainsWithNull()
    {
        CharArraySet set = new CharArraySet(1, true);
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), () => set.Contains(null, 0, 10));
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), () => set.Contains((string)null));
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), () => set.Contains((object)null));
    }

    public virtual void TestToString()
    {
        CharArraySet set = CharArraySet.Copy(Collections.Singleton("test"));
        AssertEquals("[test]", set.ToString());
        set.Add("test2");
        AssertTrue(set.ToString().Contains(", "));
    }

    public virtual void TestEqualsAndHashCode_sameContentSameIgnoreCase()
    {
        foreach (bool ignoreCase in new bool[] { false, true })
        {
            CharArraySet a = new CharArraySet(Arrays.AsList(TestStopWords), ignoreCase);
            CharArraySet b = new CharArraySet(Arrays.AsList(TestStopWords), ignoreCase);
            AssertNotSame(a, b);
            AssertTrue(a.Equals(b)); // AssertEquals would compare what is in them
            AssertEquals(a.GetHashCode(), b.GetHashCode());
        }
    }

    public virtual void TestEqualsAndHashCode_sameContentDifferentIgnoreCase()
    {
        CharArraySet sensitive = new CharArraySet(Arrays.AsList("hund", "katze"), false);
        CharArraySet insensitive = new CharArraySet(Arrays.AsList("hund", "katze"), true);
        AssertFalse(sensitive.Equals(insensitive));
        AssertNotEquals(sensitive.GetHashCode(), insensitive.GetHashCode());
    }

    public virtual void TestEqualsAndHashCode_differentContent()
    {
        CharArraySet a = new CharArraySet(Arrays.AsList("hund"), false);
        CharArraySet b = new CharArraySet(Arrays.AsList("katze"), false);
        AssertFalse(a.Equals(b));
    }

    public virtual void TestEqualsAndHashCode_ignoreCaseMixedCasing()
    {
        CharArraySet upper = new CharArraySet(Arrays.AsList("Hund", "Katze"), true);
        CharArraySet lower = new CharArraySet(Arrays.AsList("hund", "katze"), true);
        AssertTrue(upper.Equals(lower));
        AssertEquals(upper.GetHashCode(), lower.GetHashCode());
    }
}
