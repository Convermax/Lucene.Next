using System.Text.RegularExpressions;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using BreakSuggestionSortMethod = Lucene.Search.Spell.WordBreakSpellChecker.BreakSuggestionSortMethod;

namespace Lucene.Search.Spell;

public class TestWordBreakSpellChecker : LuceneTestCase
{
    private Directory dir;
    private Analyzer analyzer;

    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        analyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, true);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, analyzer);

        for (int i = 900; i < 1112; i++)
        {
            Document doc = new Document();
            string num = English.IntToEnglish(i).Replace("-", " ").Replace(",", "");
            doc.Add(NewTextField("numbers", num, Field.Store.No));
            writer.AddDocument(doc);
        }

        {
            Document doc = new Document();
            doc.Add(NewTextField("abba", "A B AB ABA BAB", Field.Store.No));
            writer.AddDocument(doc);
        }

        {
            Document doc = new Document();
            doc.Add(NewTextField("numbers", "thou hast sand betwixt thy toes", Field.Store.No));
            writer.AddDocument(doc);
        }

        {
            Document doc = new Document();
            doc.Add(NewTextField("numbers", "hundredeight eightyeight yeight", Field.Store.No));
            writer.AddDocument(doc);
        }

        {
            Document doc = new Document();
            doc.Add(NewTextField("numbers", "tres y cinco", Field.Store.No));
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();
    }

    public override void TearDown()
    {
        IOUtils.Dispose(dir, analyzer);
        base.TearDown();
    }

    public virtual void TestMaxEvaluations()
    {
        using (IndexReader ir = DirectoryReader.Open(dir))
        {
            string input = "ab".Repeat(5);
            int maxEvals = 100;
            int maxSuggestions = maxEvals * 2; // plenty

            WordBreakSpellChecker wbsp = new WordBreakSpellChecker();
            wbsp.MinBreakWordLength = 1;
            wbsp.MinSuggestionFrequency = 1;

            wbsp.MaxChanges = 2 * input.Length; // plenty
            wbsp.MaxEvaluations = maxEvals;

            Term term = new Term("abba", input);
            SuggestWord[][] sw = wbsp.SuggestWordBreaks(term, maxSuggestions, ir, SuggestMode.SuggestWhenNotInIndex, BreakSuggestionSortMethod.NumChangesThenMaxFrequency);

            // sanity check that our suggester isn't completely broken
            AssertTrue(sw.Length > 0);

            // if maxEvaluations is respected, we can't possibly have more suggestions than that
            AssertTrue(sw.Length < maxEvals);
        }
    }

    public virtual void TestSmallMaxEvaluations()
    {
        // even using small maxEvals (relative to maxChanges) should produce
        // good results if possible
        using (IndexReader ir = DirectoryReader.Open(dir))
        {
            int maxEvals = TestUtil.NextInt(Random(), 6, 20);
            int maxSuggestions = maxEvals * 10; // plenty

            WordBreakSpellChecker wbsp = new WordBreakSpellChecker();
            wbsp.MinBreakWordLength = 1;
            wbsp.MinSuggestionFrequency = 1;

            wbsp.MaxChanges = maxEvals * 10; // plenty
            wbsp.MaxEvaluations = maxEvals;

            Term term = new Term("abba", "ababab");
            SuggestWord[][] sw = wbsp.SuggestWordBreaks(term, maxSuggestions, ir, SuggestMode.SuggestWhenNotInIndex, BreakSuggestionSortMethod.NumChangesThenMaxFrequency);

            // sanity check that our suggester isn't completely broken
            AssertTrue(sw.Length > 0);

            // if maxEvaluations is respected, we can't possibly have more suggestions than that
            AssertTrue(sw.Length < maxEvals);

            // we should have been able to find this "optimal" (due to fewest num changes)
            // suggestion before hitting our small maxEvals (and before any suggests with more breaks)
            AssertEquals(2, sw[0].Length);
            AssertEquals("aba", sw[0][0].String);
            AssertEquals("bab", sw[0][1].String);
        }
    }

    public virtual void TestCombiningWords()
    {
        IndexReader ir = DirectoryReader.Open(dir);
        WordBreakSpellChecker wbsp = new WordBreakSpellChecker();

        {
            Term[] terms = new Term[] { new Term("numbers", "one"), new Term("numbers", "hun"), new Term("numbers", "dred"), new Term("numbers", "eight"), new Term("numbers", "y"), new Term("numbers", "eight") };
            wbsp.MaxChanges = 3;
            wbsp.MaxCombineWordLength = 20;
            wbsp.MinSuggestionFrequency = 1;
            CombineSuggestion[] cs = wbsp.SuggestWordCombinations(terms, 10, ir, SuggestMode.SuggestAlways);
            AssertEquals(5, cs.Length);

            AssertSuggestionEquals(cs[0], "hundred", 1.0F, 1, 2);
            AssertSuggestionEquals(cs[1], "eighty", 1.0F, 3, 4);
            AssertSuggestionEquals(cs[2], "yeight", 1.0F, 4, 5);

            for (int i = 3; i < 5; i++)
            {
                AssertEquals(3, cs[i].OriginalTermIndexes.Length);
                AssertEquals(2, cs[i].Suggestion.Score, 0);
                AssertTrue((cs[i].OriginalTermIndexes[0] == 1 && cs[i].OriginalTermIndexes[1] == 2 && cs[i].OriginalTermIndexes[2] == 3 && cs[i].Suggestion.String.Equals("hundredeight")) || (cs[i].OriginalTermIndexes[0] == 3 && cs[i].OriginalTermIndexes[1] == 4 && cs[i].OriginalTermIndexes[2] == 5 && cs[i].Suggestion.String.Equals("eightyeight")));
            }

            cs = wbsp.SuggestWordCombinations(terms, 5, ir, SuggestMode.SuggestWhenNotInIndex);
            AssertEquals(2, cs.Length);

            AssertSuggestionEquals(cs[0], "hundred", 1.0F, 1, 2);
            AssertSuggestionEquals(cs[1], "hundredeight", 2.0F, 1, 2, 3);
        }

        ir.Dispose();
    }

    public virtual void TestBreakingWords()
    {
        IndexReader ir = DirectoryReader.Open(dir);
        WordBreakSpellChecker wbsp = new WordBreakSpellChecker();

        {
            Term term = new Term("numbers", "ninetynine");
            wbsp.MaxChanges = 1;
            wbsp.MinBreakWordLength = 1;
            wbsp.MinSuggestionFrequency = 1;
            SuggestWord[][] sw = wbsp.SuggestWordBreaks(term, 5, ir, SuggestMode.SuggestWhenNotInIndex, BreakSuggestionSortMethod.NumChangesThenMaxFrequency);
            AssertEquals(1, sw.Length);
            AssertEquals(2, sw[0].Length);
            AssertSuggestionEquals(sw[0][0], "ninety", 1.0F);
            AssertSuggestionEquals(sw[0][1], "nine", 1.0F);
        }

        {
            Term term = new Term("numbers", "onethousand");
            wbsp.MaxChanges = 1;
            wbsp.MinBreakWordLength = 1;
            wbsp.MinSuggestionFrequency = 1;
            SuggestWord[][] sw = wbsp.SuggestWordBreaks(term, 2, ir, SuggestMode.SuggestWhenNotInIndex, BreakSuggestionSortMethod.NumChangesThenMaxFrequency);
            AssertEquals(1, sw.Length);
            AssertEquals(2, sw[0].Length);
            AssertSuggestionEquals(sw[0][0], "one", 1.0F);
            AssertSuggestionEquals(sw[0][1], "thousand", 1.0F);

            wbsp.MaxChanges = 2;
            wbsp.MinSuggestionFrequency = 1;
            sw = wbsp.SuggestWordBreaks(term, 1, ir, SuggestMode.SuggestWhenNotInIndex, BreakSuggestionSortMethod.NumChangesThenMaxFrequency);
            AssertEquals(1, sw.Length);
            AssertEquals(2, sw[0].Length);

            wbsp.MaxChanges = 2;
            wbsp.MinSuggestionFrequency = 2;
            sw = wbsp.SuggestWordBreaks(term, 2, ir, SuggestMode.SuggestWhenNotInIndex, BreakSuggestionSortMethod.NumChangesThenMaxFrequency);
            AssertEquals(1, sw.Length);
            AssertEquals(2, sw[0].Length);

            wbsp.MaxChanges = 2;
            wbsp.MinSuggestionFrequency = 1;
            sw = wbsp.SuggestWordBreaks(term, 2, ir, SuggestMode.SuggestWhenNotInIndex, BreakSuggestionSortMethod.NumChangesThenMaxFrequency);
            AssertEquals(2, sw.Length);
            AssertEquals(2, sw[0].Length);
            AssertSuggestionEquals(sw[0][0], "one", 1.0F);
            AssertSuggestionEquals(sw[0][1], "thousand", 1.0F);
            AssertTrue(sw[0][1].Freq > 1);
            AssertTrue(sw[0][0].Freq > sw[0][1].Freq);

            AssertEquals(3, sw[1].Length);
            AssertSuggestionEquals(sw[1][0], "one", 2.0F);
            AssertSuggestionEquals(sw[1][1], "thou", 2.0F);
            AssertSuggestionEquals(sw[1][2], "sand", 2.0F);
            AssertTrue(sw[1][0].Freq > 1);
            AssertEquals(1, sw[1][1].Freq);
            AssertEquals(1, sw[1][2].Freq);
        }

        {
            Term term = new Term("numbers", "onethousandonehundredeleven");
            wbsp.MaxChanges = 3;
            wbsp.MinBreakWordLength = 1;
            wbsp.MinSuggestionFrequency = 1;
            SuggestWord[][] sw = wbsp.SuggestWordBreaks(term, 5, ir, SuggestMode.SuggestWhenNotInIndex, BreakSuggestionSortMethod.NumChangesThenMaxFrequency);
            AssertEquals(0, sw.Length);

            wbsp.MaxChanges = 4;
            sw = wbsp.SuggestWordBreaks(term, 5, ir, SuggestMode.SuggestWhenNotInIndex, BreakSuggestionSortMethod.NumChangesThenMaxFrequency);
            AssertEquals(1, sw.Length);
            AssertEquals(5, sw[0].Length);

            wbsp.MaxChanges = 5;
            sw = wbsp.SuggestWordBreaks(term, 5, ir, SuggestMode.SuggestWhenNotInIndex, BreakSuggestionSortMethod.NumChangesThenMaxFrequency);
            AssertEquals(2, sw.Length);
            AssertEquals(5, sw[0].Length);
            AssertEquals("thousand", sw[0][1].String);
            AssertEquals(6, sw[1].Length);
            AssertEquals("thou", sw[1][1].String);
            AssertEquals("sand", sw[1][2].String);
        }

        {
            // make sure we can handle 2-char codepoints
            Term term = new Term("numbers", "\uD864\uDC79");
            wbsp.MaxChanges = 1;
            wbsp.MinBreakWordLength = 1;
            wbsp.MinSuggestionFrequency = 1;
            SuggestWord[][] sw = wbsp.SuggestWordBreaks(term, 5, ir, SuggestMode.SuggestWhenNotInIndex, BreakSuggestionSortMethod.NumChangesThenMaxFrequency);
            AssertEquals(0, sw.Length);
        }

        ir.Dispose();
    }

    public virtual void TestRandom()
    {
        int numDocs = TestUtil.NextInt(Random(), (10 * RandomMultiplier), (100 * RandomMultiplier));

        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, analyzer);
        int maxLength = TestUtil.NextInt(Random(), 5, 50);
        IList<string> originals = new List<string>(numDocs);
        IList<string[]> breaks = new List<string[]>(numDocs);
        for (int i = 0; i < numDocs; i++)
        {
            string orig = "";
            if (Random().NextBoolean())
            {
                while (BadTestString(orig))
                {
                    orig = TestUtil.RandomSimpleString(Random(), maxLength);
                }
            }
            else
            {
                while (BadTestString(orig))
                {
                    orig = TestUtil.RandomUnicodeString(Random(), maxLength);
                }
            }

            originals.Add(orig);
            int totalLength = orig.CodePointCount(0, orig.Length);
            int breakAt = orig.OffsetByCodePoints(0, TestUtil.NextInt(Random(), 1, totalLength - 1));
            string[] broken = new string[2];
            broken[0] = orig.SubstringFromTo(0, breakAt);
            broken[1] = orig.Substring(breakAt);
            breaks.Add(broken);
            Document doc = new Document();
            doc.Add(NewTextField("random_break", broken[0] + " " + broken[1], Field.Store.No));
            doc.Add(NewTextField("random_combine", orig, Field.Store.No));
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.Dispose();

        IndexReader ir = DirectoryReader.Open(dir);
        WordBreakSpellChecker wbsp = new WordBreakSpellChecker();
        wbsp.MaxChanges = 1;
        wbsp.MinBreakWordLength = 1;
        wbsp.MinSuggestionFrequency = 1;
        wbsp.MaxCombineWordLength = maxLength;
        for (int i = 0; i < originals.Count; i++)
        {
            string orig = originals[i];
            string left = breaks[i][0];
            string right = breaks[i][1];
            {
                Term term = new Term("random_break", orig);

                SuggestWord[][] sw = wbsp.SuggestWordBreaks(term, originals.Count, ir, SuggestMode.SuggestAlways, BreakSuggestionSortMethod.NumChangesThenMaxFrequency);
                bool failed = true;
                foreach (SuggestWord[] sw1 in sw)
                {
                    AssertEquals(2, sw1.Length);
                    if (sw1[0].String.Equals(left) && sw1[1].String.Equals(right))
                    {
                        failed = false;
                    }
                }

                AssertFalse("Failed getting break suggestions\n >Original: " + orig + "\n >Left: " + left + "\n >Right: " + right, failed);
            }

            {
                Term[] terms = new Term[] { new Term("random_combine", left), new Term("random_combine", right) };
                CombineSuggestion[] cs = wbsp.SuggestWordCombinations(terms, originals.Count, ir, SuggestMode.SuggestAlways);
                bool failed = true;
                foreach (CombineSuggestion cs1 in cs)
                {
                    AssertEquals(2, cs1.OriginalTermIndexes.Length);
                    if (cs1.Suggestion.String.Equals(left + right))
                    {
                        failed = false;
                    }
                }

                AssertFalse("Failed getting combine suggestions\n >Original: " + orig + "\n >Left: " + left + "\n >Right: " + right, failed);
            }
        }

        IOUtils.Dispose(ir, dir, analyzer);
    }

    private static void AssertSuggestionEquals(CombineSuggestion cs, string word, float score, params int[] termIndexes)
    {
        AssertEquals(word, cs.Suggestion.String);
        AssertEquals(score, cs.Suggestion.Score, 0);
        AssertArrayEquals(termIndexes, cs.OriginalTermIndexes);
    }

    private static void AssertSuggestionEquals(SuggestWord sw, string word, float score)
    {
        AssertEquals(word, sw.String);
        AssertEquals(score, sw.Score, 0);
    }

    private static readonly Regex mockTokenizerWhitespacePattern = new Regex("[ \\t\\r\\n]", RegexOptions.Compiled);

    private bool BadTestString(string s)
    {
        return s.CodePointCount(0, s.Length) < 2 || mockTokenizerWhitespacePattern.IsMatch(s);
    }
}
