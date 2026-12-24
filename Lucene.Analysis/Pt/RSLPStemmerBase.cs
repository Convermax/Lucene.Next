using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Pt;

/// <summary>
/// <para>
/// Base class for stemmers that use a set of RSLP-like stemming steps.
/// </para>
/// <para>
/// RSLP (Removedor de Sufixos da Lingua Portuguesa) is an algorithm designed originally for
/// stemming the Portuguese language, described in the paper <i>A Stemming Algorithm for the
/// Portuguese Language</i>, Orengo et. al.
/// </para>
/// <para>
/// Since this time a plural-only modification (RSLP-S) as well as a modification for the Galician
/// language have been implemented. This class parses a configuration file that describes <see cref="Lucene.Analysis.Pt.RSLPStemmerBase.Step"/>s, where each Step contains a set of <see cref="Lucene.Analysis.Pt.RSLPStemmerBase.Rule"/>s.
/// </para>
/// <para>
/// The general rule format is:
///
/// &lt;blockquote&gt;
/// { "suffix", N, "replacement", { "exception1", "exception2", ...}}
/// &lt;/blockquote&gt;
///
/// where:
/// </para>
/// <list type="bullet">
/// <item><description><c>suffix</c> is the suffix to be removed (such as "inho").</description></item>
/// <item><description><c>N</c> is the min stem size, where stem is defined as the candidate stem after
///       removing the suffix (but before appending the replacement!)</description></item>
/// <item><description><c>replacement</c> is an optimal string to append after removing the suffix. This can
///       be the empty string.</description></item>
/// <item><description><c>exceptions</c> is an optional list of exceptions, patterns that should not be
///       stemmed. These patterns can be specified as whole word or suffix (ends-with) patterns,
///       depending upon the exceptions format flag in the step header.</description></item>
/// </list>
/// <para>
/// A step is an ordered list of rules, with a structure in this format:
///
/// &lt;blockquote&gt;
/// { "name", N, B, { "cond1", "cond2", ... } ... rules ... };
/// &lt;/blockquote&gt;
///
/// where:
/// </para>
/// <list type="bullet">
/// <item><description><c>name</c> is a name for the step (such as "Plural").</description></item>
/// <item><description><c>N</c> is the min word size. Words that are less than this length bypass the step
///       completely, as an optimization. Note: N can be zero, in this case this implementation will
///       automatically calculate the appropriate value from the underlying rules.</description></item>
/// <item><description><c>B</c> is a "boolean" flag specifying how exceptions in the rules are matched. A
///       value of 1 indicates whole-word pattern matching, a value of 0 indicates that exceptions
///       are actually suffixes and should be matched with ends-with.</description></item>
/// <item><description><c>conds</c> are an optional list of conditions to enter the step at all. If the list
///       is non-empty, then a word must end with one of these conditions or it will bypass the step
///       completely as an optimization.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
/// <seealso href="http://www.inf.ufrgs.br/~viviane/rslp/index.htm">RSLP description</seealso>
public abstract class RSLPStemmerBase
{
    /// <summary>
    /// A basic rule, with no exceptions.
    /// </summary>
    protected class Rule
    {
        internal readonly char[] suffix;
        protected readonly char[] replacement;
        internal readonly int min;
        /// <summary>
        /// Create a rule.
        /// </summary>
        /// <param name = "suffix">suffix to remove</param>
        /// <param name = "min">minimum stem length</param>
        /// <param name = "replacement">replacement string</param>
        public Rule(string suffix, int min, string replacement)
        {
            this.suffix = suffix.ToCharArray();
            this.replacement = replacement.ToCharArray();
            this.min = min;
        }

        /// <summary>
        /// </summary>
        /// <returns>true if the word matches this rule.</returns>
        public virtual bool Matches(char[] s, int len)
        {
            return (len - suffix.Length >= min && EndsWith(s, len, suffix));
        }

        /// <summary>
        /// </summary>
        /// <returns>new valid length of the string after firing this rule.</returns>
        public virtual int Replace(char[] s, int len)
        {
            if (replacement.Length > 0)
            {
                Array.Copy(replacement, 0, s, len - suffix.Length, replacement.Length);
            }

            return len - suffix.Length + replacement.Length;
        }
    }

    /// <summary>
    /// A rule with a set of whole-word exceptions.
    /// </summary>
    protected class RuleWithSetExceptions : Rule
    {
        protected readonly CharArraySet exceptions;
        public RuleWithSetExceptions(string suffix, int min, string replacement, string[] exceptions) : base(suffix, min, replacement)
        {
            for (int i = 0; i < exceptions.Length; i++)
            {
                if (!exceptions[i].EndsWith(suffix, StringComparison.Ordinal))
                    throw new Exception("useless exception '" + exceptions[i] + "' does not end with '" + suffix + "'");
            }

            this.exceptions = new CharArraySet(Arrays.AsList(exceptions), false);
        }

        public override bool Matches(char[] s, int len)
        {
            return base.Matches(s, len) && !exceptions.Contains(s, 0, len);
        }
    }

    /// <summary>
    /// A rule with a set of exceptional suffixes.
    /// </summary>
    protected class RuleWithSuffixExceptions : Rule
    {
        // TODO: use a more efficient datastructure: automaton?
        protected readonly char[][] exceptions;
        public RuleWithSuffixExceptions(string suffix, int min, string replacement, string[] exceptions) : base(suffix, min, replacement)
        {
            for (int i = 0; i < exceptions.Length; i++)
            {
                if (!exceptions[i].EndsWith(suffix, StringComparison.Ordinal))
                    throw new Exception("warning: useless exception '" + exceptions[i] + "' does not end with '" + suffix + "'");
            }

            this.exceptions = new char[exceptions.Length][];
            for (int i = 0; i < exceptions.Length; i++)
                this.exceptions[i] = exceptions[i].ToCharArray();
        }

        public override bool Matches(char[] s, int len)
        {
            if (!base.Matches(s, len))
                return false;
            for (int i = 0; i < exceptions.Length; i++)
                if (EndsWith(s, len, exceptions[i]))
                    return false;
            return true;
        }
    }

    /// <summary>
    /// A step containing a list of rules.
    /// </summary>
    protected class Step
    {
        internal readonly string name;
        protected readonly Rule[] rules;
        protected readonly int min;
        protected readonly char[][] suffixes;
        /// <summary>
        /// Create a new step
        /// </summary>
        /// <param name = "name">Step's name.</param>
        /// <param name = "rules">an ordered list of rules.</param>
        /// <param name = "min">minimum word size. if this is 0 it is automatically calculated.</param>
        /// <param name = "suffixes">optional list of conditional suffixes. may be null.</param>
        public Step(string name, Rule[] rules, int min, string[] suffixes)
        {
            this.name = name;
            this.rules = rules;
            if (min == 0)
            {
                min = int.MaxValue;
                foreach (Rule r in rules)
                    min = Math.Min(min, r.min + r.suffix.Length);
            }

            this.min = min;
            if (suffixes == null || suffixes.Length == 0)
            {
                this.suffixes = null;
            }
            else
            {
                this.suffixes = new char[suffixes.Length][];
                for (int i = 0; i < suffixes.Length; i++)
                    this.suffixes[i] = suffixes[i].ToCharArray();
            }
        }

        /// <summary>
        /// </summary>
        /// <returns>new valid length of the string after applying the entire step.</returns>
        public virtual int Apply(char[] s, int len)
        {
            if (len < min)
                return len;
            if (suffixes != null)
            {
                bool found = false;
                for (int i = 0; i < suffixes.Length; i++)
                    if (EndsWith(s, len, suffixes[i]))
                    {
                        found = true;
                        break;
                    }

                if (!found)
                    return len;
            }

            for (int i = 0; i < rules.Length; i++)
            {
                if (rules[i].Matches(s, len))
                    return rules[i].Replace(s, len);
            }

            return len;
        }
    }

    /// <summary>
    /// Parse a resource file into an RSLP stemmer description.
    /// </summary>
    /// <returns>a Map containing the named Steps in this description.</returns>
    protected static Dictionary<string, Step> Parse(Type clazz, string resource)
    {
        // TODO: this parser is ugly, but works. use a jflex grammar instead.
        try
        {
            Stream @is = clazz.GetResourceAsStream(resource);
            LineNumberReader r = new LineNumberReader(new StreamReader(@is, Encoding.UTF8));
            Dictionary<string, Step> steps = new Dictionary<string, Step>();
            string step;
            while ((step = ReadLine(r)) != null)
            {
                Step s = ParseStep(r, step);
                steps.Put(s.name, s);
            }

            r.Dispose();
            return steps;
        }
        catch (IOException e)
        {
            throw new Exception(nameof(IOException), e);
        }
    }

    private static readonly Regex headerPattern = new Regex("^\\{\\s*\"([^\"]*)\",\\s*([0-9]+),\\s*(0|1),\\s*\\{(.*)\\},\\s*$", RegexOptions.Compiled);
    private static readonly Regex stripPattern = new Regex("^\\{\\s*\"([^\"]*)\",\\s*([0-9]+)\\s*\\}\\s*(,|(\\}\\s*;))$", RegexOptions.Compiled);
    private static readonly Regex repPattern = new Regex("^\\{\\s*\"([^\"]*)\",\\s*([0-9]+),\\s*\"([^\"]*)\"\\}\\s*(,|(\\}\\s*;))$", RegexOptions.Compiled);
    private static readonly Regex excPattern = new Regex("^\\{\\s*\"([^\"]*)\",\\s*([0-9]+),\\s*\"([^\"]*)\",\\s*\\{(.*)\\}\\s*\\}\\s*(,|(\\}\\s*;))$", RegexOptions.Compiled);
    private static Step ParseStep(LineNumberReader r, string header)
    {
        Matcher matcher = headerPattern.Matcher(header);
        if (!matcher.Find())
        {
            throw new Exception("Illegal Step header specified at line " + r.GetLineNumber());
        }

        if (Asserts.Enabled && !(matcher.GroupCount() == 4))
            throw new InvalidOperationException("matcher.GroupCount()==4");
        string name = matcher.Group(1);
        int min = int.Parse(matcher.Group(2), CultureInfo.InvariantCulture);
        int type = int.Parse(matcher.Group(3), CultureInfo.InvariantCulture);
        string[] suffixes = ParseList(matcher.Group(4));
        Rule[] rules = ParseRules(r, type);
        return new Step(name, rules, min, suffixes);
    }

    private static Rule[] ParseRules(LineNumberReader r, int type)
    {
        IList<Rule> rules = new List<Rule>();
        string line;
        while ((line = ReadLine(r)) != null)
        {
            Matcher matcher = stripPattern.Matcher(line);
            if (matcher.Matches())
            {
                rules.Add(new Rule(matcher.Group(1), int.Parse(matcher.Group(2), CultureInfo.InvariantCulture), ""));
            }
            else
            {
                matcher = repPattern.Matcher(line);
                if (matcher.Matches())
                {
                    rules.Add(new Rule(matcher.Group(1), int.Parse(matcher.Group(2), CultureInfo.InvariantCulture), matcher.Group(3)));
                }
                else
                {
                    matcher = excPattern.Matcher(line);
                    if (matcher.Matches())
                    {
                        if (type == 0)
                        {
                            rules.Add(new RuleWithSuffixExceptions(matcher.Group(1), int.Parse(matcher.Group(2), CultureInfo.InvariantCulture), matcher.Group(3), ParseList(matcher.Group(4))));
                        }
                        else
                        {
                            rules.Add(new RuleWithSetExceptions(matcher.Group(1), int.Parse(matcher.Group(2), CultureInfo.InvariantCulture), matcher.Group(3), ParseList(matcher.Group(4))));
                        }
                    }
                    else
                    {
                        throw new Exception("Illegal Step rule specified at line " + r.GetLineNumber());
                    }
                }
            }

            if (line.EndsWith(";", StringComparison.Ordinal))
                return rules.ToArray();
        }

        return null;
    }

    private static string[] ParseList(string s)
    {
        if (s.Length == 0)
            return null;
        string[] list = s.SplitJava(",");
        for (int i = 0; i < list.Length; i++)
            list[i] = ParseString(list[i].Trim());
        return list;
    }

    private static string ParseString(string s)
    {
        return s.Substring(1, s.Length - 2);
    }

    private static string ReadLine(LineNumberReader r)
    {
        string line = null;
        while ((line = r.ReadLine()) != null)
        {
            line = line.Trim();
            if (line.Length > 0 && line.CharAt(0) != '#')
                return line;
        }

        return line;
    }
}
