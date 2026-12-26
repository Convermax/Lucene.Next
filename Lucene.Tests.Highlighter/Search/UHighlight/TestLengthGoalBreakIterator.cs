using Lucene.Analysis;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.UHighlight;

public class TestLengthGoalBreakIterator : LuceneTestCase
{
    private static readonly string field = "body";
    private static readonly float[] Aligns = new float[] { 0.0F, 0.5F, 1.0F };

    // We test LengthGoalBreakIterator as it is used by the UnifiedHighlighter instead of directly,
    // because it is
    //  not a general purpose BreakIterator.  A unit test of it directly wouldn't give as much
    // confidence.
    private readonly Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true); // whitespace, punctuation, lowercase

    // We do a '.' BreakIterator and test varying the length goal.
    //                      0         1
    //                      01234567890123456789
    internal static readonly string Content = "Aa bb. Cc dd. Ee ff";
    internal static readonly string Content2 = "Aa bb Cc dd X Ee ff Gg hh.";
    internal static readonly string Content3 = "Aa bbcc ddxyzee ffgg hh.";

    public virtual void TestFragmentAlignmentConstructor()
    {
        BreakIterator baseBI = new CustomSeparatorBreakIterator('.');
        // test fragmentAlignment validation
        float[] valid_aligns = new float[] { 0.0F, 0.3333F, 0.5F, 0.99F, 1.0F };
        foreach (float alignment in valid_aligns)
        {
            LengthGoalBreakIterator.CreateClosestToLength(baseBI, 50, alignment);
        }

        float[] invalid_aligns = new float[] { -0.01F, -1.0F, 1.5F, float.NaN, float.NegativeInfinity, float.PositiveInfinity };
        foreach (float alignment in invalid_aligns)
        {
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
            {
                LengthGoalBreakIterator.CreateClosestToLength(baseBI, 50, alignment);
            });
        }
    }

    public virtual void TestTargetLen()
    {
        // "goal" means target length goal to find closest break

        // at first word:
        Query query = Query("aa");
        AssertEquals("almost two sent A", "<b>Aa</b> bb.", HighlightClosestToLen(Content, query, 7, 0.0F));
        AssertEquals("almost two sent B", "<b>Aa</b> bb.", HighlightClosestToLen(Content, query, 15, 0.5F));
        AssertEquals("almost two sent C", "<b>Aa</b> bb.", HighlightClosestToLen(Content, query, 64, 1.0F));
        AssertEquals("barely two sent A", "<b>Aa</b> bb. Cc dd.", HighlightClosestToLen(Content, query, 8, 0.0F));
        AssertEquals("barely two sent B", "<b>Aa</b> bb. Cc dd.", HighlightClosestToLen(Content, query, 16, 0.5F));
        AssertEquals("long goal A", "<b>Aa</b> bb. Cc dd. Ee ff", HighlightClosestToLen(Content, query, 14 + Random().NextInt(20), 0.0F));
        AssertEquals("long goal B", "<b>Aa</b> bb. Cc dd. Ee ff", HighlightClosestToLen(Content, query, 28 + Random().NextInt(20), 0.5F));
        // at some word not at start of passage
        query = Query("dd");
        foreach (float align in Aligns)
        {
            // alignment is not meaningful if fragsize is shorter than or closer to match-fragment
            // boundaries
            AssertEquals("short goal " + JavaText.Format(align), " Cc <b>dd</b>.", HighlightClosestToLen(Content, query, Random().NextInt(4), align));
        }
        // preceding/following inclusion by alignment parameter
        AssertEquals("barely two sent A", " Cc <b>dd</b>. Ee ff", HighlightClosestToLen(Content, query, 11, 0.0F));
        AssertEquals("barely two sent B", " Cc <b>dd</b>. Ee ff", HighlightClosestToLen(Content, query, 11, 0.5F));
        AssertEquals("barely two sent C", "Aa bb. Cc <b>dd</b>.", HighlightClosestToLen(Content, query, 11, 1.0F));
        AssertEquals("long goal A", " Cc <b>dd</b>. Ee ff", HighlightClosestToLen(Content, query, 17 + Random().NextInt(20), 0.0F));
        AssertEquals("long goal B", "Aa bb. Cc <b>dd</b>. Ee ff", HighlightClosestToLen(Content, query, 17 + Random().NextInt(20), 0.5F));
        AssertEquals("long goal C", "Aa bb. Cc <b>dd</b>.", HighlightClosestToLen(Content, query, 17 + Random().NextInt(20), 1.0F));

        query = Query("ddxyzee");
        AssertEquals("test fragment search from the middle of the match; almost including", "<b>ddxyzee</b> ", HighlightClosestToLen(Content3, query, 7, 0.5F, 1, ' '));
        AssertEquals("test fragment search from the middle of the match; barely including", "bbcc <b>ddxyzee</b> ffgg ", HighlightClosestToLen(Content3, query, 14, 0.5F, 1, ' '));
    }

    public virtual void TestMinLen()
    {
        // minLen mode is simpler than targetLen... just test a few cases
        Query query = Query("dd");
        AssertEquals("almost two sent A", " Cc <b>dd</b>.", HighlightMinLen(Content, query, 0, 0.0F));
        AssertEquals("almost two sent B", " Cc <b>dd</b>.", HighlightMinLen(Content, query, 1, 0.5F));
        AssertEquals("almost two sent C", " Cc <b>dd</b>.", HighlightMinLen(Content, query, 5, 1.0F));

        AssertEquals("barely two sent A", " Cc <b>dd</b>. Ee ff", HighlightMinLen(Content, query, 1, 0.0F));
        AssertEquals("barely two sent B", " Cc <b>dd</b>. Ee ff", HighlightMinLen(Content, query, 2, 0.5F));
        AssertEquals("barely two sent C", "Aa bb. Cc <b>dd</b>.", HighlightMinLen(Content, query, 7, 1.0F));
        AssertEquals("barely two sent D/a", " Cc <b>dd</b>.", HighlightMinLen(Content, query, 2, 0.55F));
        AssertEquals("barely two sent D/b", " Cc <b>dd</b>. Ee ff", HighlightMinLen(Content, query, 3, 0.55F));
        AssertEquals("barely two sent E/a", " Cc <b>dd</b>. Ee ff", HighlightMinLen(Content, query, 10, 0.5F));
        AssertEquals("barely two sent E/b", "Aa bb. Cc <b>dd</b>. Ee ff", HighlightMinLen(Content, query, 10, 0.7F));
        AssertEquals("barely two sent E/c", "Aa bb. Cc <b>dd</b>.", HighlightMinLen(Content, query, 9, 0.9F));

        query = Query("ddxyzee");
        AssertEquals("test fragment search from the middle of the match; almost including", "<b>ddxyzee</b> ", HighlightMinLen(Content3, query, 7, 0.5F, ' '));
        AssertEquals("test fragment search from the middle of the match; barely including", "bbcc <b>ddxyzee</b> ffgg ", HighlightMinLen(Content3, query, 8, 0.5F, ' '));
    }

    public virtual void TestMinLenPrecision()
    {
        Query query = Query("x");
        AssertEquals("test absolute minimal length", "<b>X</b> ", HighlightMinLen(Content2, query, 1, 0.5F, ' '));
        AssertEquals("test slightly above minimal length", "dd <b>X</b> Ee ", HighlightMinLen(Content2, query, 4, 0.5F, ' '));
    }

    public virtual void TestDefaultSummaryTargetLen()
    {
        Query query = Query("zz");
        foreach (float align in Aligns)
        { // alignment is not used for creating default-summary
            AssertEquals("Aa bb.", HighlightClosestToLen(Content, query, 6 + Random().NextInt(4), align));
            AssertEquals("Aa bb. Cc dd.", HighlightClosestToLen(Content, query, 12 + Random().NextInt(4), align));
            AssertEquals("Aa bb. Cc dd. Ee ff", HighlightClosestToLen(Content, query, 17 + Random().NextInt(20), align));
        }

        AssertEquals("Aa bb. Cc dd.", HighlightClosestToLen(Content, query, 6 + Random().NextInt(4), 0.0F, 2));
    }

    private Query Query(string qStr)
    {
        return new QueryBuilder(analyzer).CreateBooleanQuery(field, qStr);
    }

    private string HighlightClosestToLen(string content, Query query, int lengthGoal, float fragAlign)
    {
        return HighlightClosestToLen(content, query, lengthGoal, fragAlign, 1);
    }

    private string HighlightClosestToLen(string content, Query query, int lengthGoal, float fragAlign, int maxPassages)
    {
        return HighlightClosestToLen(content, query, lengthGoal, fragAlign, maxPassages, '.');
    }

    private string HighlightClosestToLen(string content, Query query, int lengthGoal, float fragAlign, int maxPassages, char separator)
    {
        UnifiedHighlighter highlighter = UnifiedHighlighter.BuilderWithoutSearcher(analyzer).WithBreakIterator(() => LengthGoalBreakIterator.CreateClosestToLength(new CustomSeparatorBreakIterator(separator), lengthGoal, fragAlign)).Build();
        return highlighter.HighlightWithoutSearcher(field, query, content, maxPassages).ToString();
    }

    private string HighlightMinLen(string content, Query query, int lengthGoal, float fragAlign)
    {
        return HighlightMinLen(content, query, lengthGoal, fragAlign, '.');
    }

    private string HighlightMinLen(string content, Query query, int lengthGoal, float fragAlign, char separator)
    {
        // differs from above only by "createMinLength"
        UnifiedHighlighter highlighter = UnifiedHighlighter.BuilderWithoutSearcher(analyzer).WithBreakIterator(() => LengthGoalBreakIterator.CreateMinLength(new CustomSeparatorBreakIterator(separator), lengthGoal, fragAlign)).Build();
        return highlighter.HighlightWithoutSearcher(field, query, content, 1).ToString();
    }
}
