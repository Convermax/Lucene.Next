using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Lucene.Util.Automaton;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;
using static Lucene.Analysis.Hunspell.AffixKind;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Lucene.Analysis.Hunspell;
public interface AffixCondition
{
    public static string ALWAYS_TRUE_KEY = ".*";
    public static AffixCondition ALWAYS_TRUE = new AnonymousAffixCondition();
    private class AnonymousAffixCondition: AffixCondition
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

    public static AffixCondition ALWAYS_FALSE = new AnonymousAffixCondition1();
    private class AnonymousAffixCondition1 : AffixCondition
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
    /// <summary>
    /// </summary>
    /// <returns>a key used to deduplicate same condition+strip+kind triples. For trivial conditions
    ///     that need no check, {@link #ALWAYS_TRUE_KEY} is returned.</returns>
    static string UniqueKey(AffixKind kind, string strip, string condition)
    {
        if (".".Equals(condition) || kind == PREFIX && strip.StartsWith(condition, StringComparison.Ordinal) || kind == SUFFIX && strip.EndsWith(condition, StringComparison.Ordinal) && !IsRegexp(condition))
        {
            return ALWAYS_TRUE_KEY;
        }

        return condition + " " + kind + " " + strip;
    }

    /// <summary>
    /// Analyzes the given affix kind, strip and condition and returns an object able to efficiently
    /// check that condition.
    /// </summary>
    static AffixCondition Compile(AffixKind kind, string strip, string condition, string line)
    {
        if (!IsRegexp(condition))
        {
            if (kind == SUFFIX && condition.EndsWith(strip, StringComparison.Ordinal))
            {
                return SubstringCondition(kind, condition.Substring(0, condition.Length - strip.Length));
            }

            if (kind == PREFIX && condition.StartsWith(strip, StringComparison.Ordinal))
            {
                return SubstringCondition(kind, condition.Substring(strip.Length));
            }

            return ALWAYS_FALSE;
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
                string regex = kind == PREFIX ? ".*" + condition : condition + ".*";
                return strip.Matches(regex) ? ALWAYS_TRUE : ALWAYS_FALSE;
            }

            if (kind == PREFIX)
            {
                int subsplit = SkipCharPatterns(condition, strip.Length);
                if (!strip.Matches(condition.Substring(0, subsplit)))
                {
                    return ALWAYS_FALSE;
                }

                return RegexpCondition(kind, condition.Substring(subsplit), conditionChars - strip.Length);
            }

            int split = SkipCharPatterns(condition, conditionChars - strip.Length);
            if (!strip.Matches(condition.Substring(split)))
            {
                return ALWAYS_FALSE;
            }

            return RegexpCondition(kind, condition.Substring(0, split), conditionChars - strip.Length);
        }
        catch (Exception _) when (_ is PatternSyntaxException or RegexParseException)
        {
            return ALWAYS_FALSE;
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

    private static AffixCondition SubstringCondition(AffixKind kind, string stemCondition)
    {
        bool forSuffix = kind == AffixKind.SUFFIX;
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

    private static AffixCondition RegexpCondition(AffixKind kind, string condition, int charCount)
    {
        bool forSuffix = kind == AffixKind.SUFFIX;
        CharacterRunAutomaton automaton = new CharacterRunAutomaton(Operations.Determinize(new RegExp(EscapeDash(condition), RegExp.NONE).ToAutomaton(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT));
        return new DummyAffixCondition(((word, offset, length) => length >= charCount && automaton.Run(word, forSuffix ? offset + length - charCount : offset, charCount)));
    }

    public class DummyAffixCondition : AffixCondition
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