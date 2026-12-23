using static Lucene.Analysis.Util.StemmerUtil;
using Lucene.Analysis;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;
using static Lucene.Analysis.Util.StemmerUtil;
using System.Globalization;

namespace Lucene.Analysis.Pt;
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

            this.exceptions = new CharArraySet(DummyArrays.AsList(exceptions), false);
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
            System.IO.Stream @is = clazz.GetResourceAsStream(resource);
            LineNumberReader r = new LineNumberReader(new System.IO.StreamReader(@is, Encoding.UTF8));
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
        catch (System.IO.IOException e)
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