using System.Text.RegularExpressions;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Pattern;

/// <summary>
/// <para>
/// CaptureGroup uses Java regexes to emit multiple tokens - one for each capture group in one or
/// more patterns.
/// </para>
/// <para>
/// For example, a pattern like:
/// </para>
/// <para>
/// <c>"(https?://([a-zA-Z\-_0-9.]+))"</c>
/// </para>
/// <para>
/// when matched against the string "http://www.foo.com/index" would return the tokens
/// "https://www.foo.com" and "www.foo.com".
/// </para>
/// <para>
/// If none of the patterns match, or if preserveOriginal is true, the original token will be
/// preserved.
/// </para>
/// <para>
/// Each pattern is matched as often as it can be, so the pattern <c>"(...)"</c>, when
/// matched against <c>"abcdefghi"</c> would produce <c>["abc","def","ghi"]</c>
/// </para>
/// <para>
/// A camelCaseFilter could be written as:
/// </para>
/// <para>
/// <c>"([A-Z]{2,})", "(?&lt;![A-Z])([A-Z][a-z]+)", "(?:^|\\b|(?&lt;=[0-9_])|(?&lt;=[A-Z]{2}))([a-z]+)", "([0-9]+)"</c>
/// </para>
/// <para>
/// plus if <c>PreserveOriginal</c> is true, it would also return <c>"camelCaseFilter"</c>
/// </para>
/// </summary>
public sealed class PatternCaptureGroupTokenFilter : TokenFilter
{
    private readonly ICharTermAttribute charTermAttr;
    private readonly IPositionIncrementAttribute posAttr;
    private State state;
    private readonly Matcher[] matchers;
    private readonly CharsRefBuilder spare = new CharsRefBuilder();
    private readonly int[] groupCounts;
    private readonly bool preserveOriginal;
    private int[] currentGroup;
    private int currentMatcher;
    /// <param name="input">the input <see cref="Lucene.Analysis.TokenStream"/></param>
    /// <param name="preserveOriginal">set to true to return the original token even if one of the patterns
    ///     matches</param>
    /// <param name="patterns">an array of <c>Pattern</c> objects to match against each token</param>
    public PatternCaptureGroupTokenFilter(TokenStream input, bool preserveOriginal, params Regex[] patterns) : base(input)
    {
        charTermAttr = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        posAttr = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        this.preserveOriginal = preserveOriginal;
        this.matchers = new Matcher[patterns.Length];
        this.groupCounts = new int[patterns.Length];
        this.currentGroup = new int[patterns.Length];
        for (int i = 0; i < patterns.Length; i++)
        {
            this.matchers[i] = patterns[i].Matcher("");
            this.groupCounts[i] = this.matchers[i].GroupCount;
            this.currentGroup[i] = -1;
        }
    }

    private bool NextCapture()
    {
        int min_offset = int.MaxValue;
        currentMatcher = -1;
        Matcher matcher;
        for (int i = 0; i < matchers.Length; i++)
        {
            matcher = matchers[i];
            if (currentGroup[i] == -1)
            {
                currentGroup[i] = matcher.Find() ? 1 : 0;
            }

            if (currentGroup[i] != 0)
            {
                while (currentGroup[i] < groupCounts[i] + 1)
                {
                    int start = matcher.GetStart(currentGroup[i]);
                    int end = matcher.GetEnd(currentGroup[i]);
                    if (start == end || preserveOriginal && start == 0 && spare.Length == end)
                    {
                        currentGroup[i]++;
                        continue;
                    }

                    if (start < min_offset)
                    {
                        min_offset = start;
                        currentMatcher = i;
                    }

                    break;
                }

                if (currentGroup[i] == groupCounts[i] + 1)
                {
                    currentGroup[i] = -1;
                    i--;
                }
            }
        }

        return currentMatcher != -1;
    }

    public override bool IncrementToken()
    {
        if (currentMatcher != -1 && NextCapture())
        {
            if (Asserts.Enabled && !(state != null))
                throw new InvalidOperationException("state!=null");
            ClearAttributes();
            RestoreState(state);
            int start = matchers[currentMatcher].GetStart(currentGroup[currentMatcher]);
            int end = matchers[currentMatcher].GetEnd(currentGroup[currentMatcher]);
            posAttr.PositionIncrement = 0;
            charTermAttr.CopyBuffer(spare.Chars, start, end - start);
            currentGroup[currentMatcher]++;
            return true;
        }

        if (!input.IncrementToken())
        {
            return false;
        }

        char[] buffer = charTermAttr.Buffer;
        int length = charTermAttr.Length;
        spare.CopyChars(buffer, 0, length);
        state = CaptureState();
        for (int i = 0; i < matchers.Length; i++)
        {
            matchers[i].Reset(spare.Get().ToString());
            currentGroup[i] = -1;
        }

        if (preserveOriginal)
        {
            currentMatcher = 0;
        }
        else if (NextCapture())
        {
            int start = matchers[currentMatcher].GetStart(currentGroup[currentMatcher]);
            int end = matchers[currentMatcher].GetEnd(currentGroup[currentMatcher]);
            // if we start at 0 we can simply set the length and save the copy
            if (start == 0)
            {
                charTermAttr.SetLength(end);
            }
            else
            {
                charTermAttr.CopyBuffer(spare.Chars, start, end - start);
            }

            currentGroup[currentMatcher]++;
        }

        return true;
    }

    public override void Reset()
    {
        base.Reset();
        state = null;
        currentMatcher = -1;
    }
}
