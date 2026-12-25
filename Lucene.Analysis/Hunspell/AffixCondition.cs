using System.Text;
using System.Text.RegularExpressions;
using Lucene.Util.Automaton;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// Checks the "condition" part of affix definition, as in
///
/// <code>
/// PFX flag stripping prefix [condition [morphological_fields...]]
/// </code>
/// </summary>
internal interface IAffixCondition
{
    public static string AlwaysTrueKey = ".*";
    public static IAffixCondition AlwaysTrue = new AnonymousAffixCondition();
    private class AnonymousAffixCondition : IAffixCondition
    {
        public bool AcceptsStem(string stem)
        {
            return true;
        }

        public bool AcceptsStem(char[] word, int offset, int length)
        {
            return true;
        }
    }

    public static IAffixCondition AlwaysFalse = new AnonymousAffixCondition1();
    private class AnonymousAffixCondition1 : IAffixCondition
    {
        public bool AcceptsStem(string stem)
        {
            return false;
        }

        public bool AcceptsStem(char[] word, int offset, int length)
        {
            return false;
        }
    }
    bool AcceptsStem(string stem)
    {
        return AcceptsStem(stem.ToCharArray(), 0, stem.Length);
    }

    /// <summary>
    /// </summary>
    /// <returns>whether the given word matches this condition as a stem with both "strip" and "affix"
    ///     removed</returns>
    bool AcceptsStem(char[] word, int offset, int length);
    /// <returns>a key used to deduplicate same condition+strip+kind triples. For trivial conditions
    ///     that need no check, <see cref="AlwaysTrueKey"/> is returned.</returns>
    static string UniqueKey(AffixKind kind, string strip, string condition)
    {
        if (".".Equals(condition) || kind == AffixKind.Prefix && strip.StartsWith(condition, StringComparison.Ordinal) || kind == AffixKind.Suffix && strip.EndsWith(condition, StringComparison.Ordinal) && !IsRegexp(condition))
        {
            return AlwaysTrueKey;
        }

        return condition + " " + kind.Name() + " " + strip;
    }

    /// <summary>
    /// Analyzes the given affix kind, strip and condition and returns an object able to efficiently
    /// check that condition.
    /// </summary>
    static IAffixCondition Compile(AffixKind kind, string strip, string condition, string line)
    {
        if (!IsRegexp(condition))
        {
            if (kind == AffixKind.Suffix && condition.EndsWith(strip, StringComparison.Ordinal))
            {
                return SubstringCondition(kind, condition.Substring(0, condition.Length - strip.Length));
            }

            if (kind == AffixKind.Prefix && condition.StartsWith(strip, StringComparison.Ordinal))
            {
                return SubstringCondition(kind, condition.Substring(strip.Length));
            }

            return AlwaysFalse;
        }

        int lastBracket = condition.LastIndexOf('[');
        if (lastBracket >= 0 && condition.IndexOf(']', lastBracket + 1) < 0)
        {
            // unclosed [ is tolerated by Hunspell and occurs in some dictionaries
            condition = condition + "]";
        }

        try
        {
            int conditionChars = CountCharPatterns(condition);
            if (conditionChars <= strip.Length)
            {
                string regex = kind == AffixKind.Prefix ? ".*" + condition : condition + ".*";
                return strip.Matches(regex) ? AlwaysTrue : AlwaysFalse;
            }

            if (kind == AffixKind.Prefix)
            {
                int subsplit = SkipCharPatterns(condition, strip.Length);
                if (!strip.Matches(condition.Substring(0, subsplit)))
                {
                    return AlwaysFalse;
                }

                return RegexpCondition(kind, condition.Substring(subsplit), conditionChars - strip.Length);
            }

            int split = SkipCharPatterns(condition, conditionChars - strip.Length);
            if (!strip.Matches(condition.Substring(split)))
            {
                return AlwaysFalse;
            }

            return RegexpCondition(kind, condition.Substring(0, split), conditionChars - strip.Length);
        }
        catch (Exception e) when (e is PatternSyntaxException or RegexParseException)
        {
            return AlwaysFalse;
        }
        catch (Exception e)
        {
            throw new ArgumentException("On line: " + line, e);
        }
    }

    private static int SkipCharPatterns(string condition, int count)
    {
        int pos = 0;
        for (int i = 0; i < count; i++)
            pos = SkipCharPattern(condition, pos);
        return pos;
    }

    private static int CountCharPatterns(string condition)
    {
        int conditionChars = 0;
        for (int i = 0; i < condition.Length; i = SkipCharPattern(condition, i))
            conditionChars++;
        return conditionChars;
    }

    private static int SkipCharPattern(string condition, int pos)
    {
        if (condition.CharAt(pos) == '[')
        {
            pos = condition.IndexOf(']', pos + 1);
            if (pos < 0)
            {
                throw new InvalidOperationException("Malformed condition " + condition);
            }
        }

        return pos + 1;
    }

    private static bool IsRegexp(string condition)
    {
        return condition.Contains("[") || condition.Contains(".") || condition.Contains("-");
    }

    private static IAffixCondition SubstringCondition(AffixKind kind, string stemCondition)
    {
        bool forSuffix = kind == AffixKind.Suffix;
        int condLength = stemCondition.Length;
        return new DummyAffixCondition((word, offset, length) =>
        {
            if (length < condLength)
            {
                return false;
            }

            int matchStart = forSuffix ? offset + length - condLength : offset;
            for (int i = 0; i < condLength; i++)
            {
                if (stemCondition.CharAt(i) != word[matchStart + i])
                {
                    return false;
                }
            }

            return true;
        });
    }

    private static IAffixCondition RegexpCondition(AffixKind kind, string condition, int charCount)
    {
        bool forSuffix = kind == AffixKind.Suffix;
        CharacterRunAutomaton automaton = new CharacterRunAutomaton(Operations.Determinize(new RegExp(EscapeDash(condition), RegExp.None).ToAutomaton(), Operations.DefaultDeterminizeWorkLimit));
        return new DummyAffixCondition((word, offset, length) => length >= charCount && automaton.Run(word, forSuffix ? offset + length - charCount : offset, charCount));
    }

    public class DummyAffixCondition : IAffixCondition
    {
        private Func<char[], int, int, bool> callback;

        public DummyAffixCondition(Func<char[], int, int, bool> callback)
        {
            this.callback = callback;
        }

        public bool AcceptsStem(char[] word, int offset, int length)
        {
            return callback(word, offset, length);
        }
    }

    // "dash hasn't got special meaning" (we must escape it)
    private static string EscapeDash(string re)
    {
        if (!re.Contains("-"))
            return re;
        // we have to be careful, even though dash doesn't have a special meaning,
        // some dictionaries already escape it (e.g. pt_PT), so we don't want to nullify it
        StringBuilder escaped = new StringBuilder();
        for (int i = 0; i < re.Length; i++)
        {
            char c = re.CharAt(i);
            if (c == '-')
            {
                escaped.Append("\\-");
            }
            else
            {
                escaped.Append(c);
                if (c == '\\' && i + 1 < re.Length)
                {
                    escaped.Append(re.CharAt(i + 1));
                    i++;
                }
            }
        }

        return escaped.ToString();
    }
}
