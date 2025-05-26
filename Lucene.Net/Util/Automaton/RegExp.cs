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

namespace Org.Apache.Lucene.Util.Automaton;
public class RegExp
{
    /// <summary>
    /// The type of expression represented by a RegExp node.
    /// </summary>
    public enum Kind
    {
        /// <summary>
        /// The union of two expressions
        /// </summary>
        REGEXP_UNION,
        /// <summary>
        /// A sequence of two expressions
        /// </summary>
        REGEXP_CONCATENATION,
        /// <summary>
        /// The intersection of two expressions
        /// </summary>
        REGEXP_INTERSECTION,
        /// <summary>
        /// An optional expression
        /// </summary>
        REGEXP_OPTIONAL,
        /// <summary>
        /// An expression that repeats
        /// </summary>
        REGEXP_REPEAT,
        /// <summary>
        /// An expression that repeats a minimum number of times
        /// </summary>
        REGEXP_REPEAT_MIN,
        /// <summary>
        /// An expression that repeats a minimum and maximum number of times
        /// </summary>
        REGEXP_REPEAT_MINMAX,
        /// <summary>
        /// The complement of a character class
        /// </summary>
        REGEXP_COMPLEMENT,
        /// <summary>
        /// A Character
        /// </summary>
        REGEXP_CHAR,
        /// <summary>
        /// A Character range
        /// </summary>
        REGEXP_CHAR_RANGE,
        /// <summary>
        /// Any Character allowed
        /// </summary>
        REGEXP_ANYCHAR,
        /// <summary>
        /// An empty expression
        /// </summary>
        REGEXP_EMPTY,
        /// <summary>
        /// A string expression
        /// </summary>
        REGEXP_STRING,
        /// <summary>
        /// Any string allowed
        /// </summary>
        REGEXP_ANYSTRING,
        /// <summary>
        /// An Automaton expression
        /// </summary>
        REGEXP_AUTOMATON,
        /// <summary>
        /// An Interval expression
        /// </summary>
        REGEXP_INTERVAL,
        /// <summary>
        /// An expression for a pre-defined class e.g. \w
        /// </summary>
        REGEXP_PRE_CLASS,
        /// <summary>
        /// The complement of an expression.
        /// </summary>
        /// <remarks>@deprecatedWill be removed in Lucene 11</remarks>
        REGEXP_DEPRECATED_COMPLEMENT
    }

    // -----  Syntax flags ( <= 0xff )  ------
    /// <summary>
    /// Syntax flag, enables intersection (<code>&amp;</code>).
    /// </summary>
    public static readonly int INTERSECTION = 0x0001;
    /// <summary>
    /// Syntax flag, enables empty language (<code>#</code>).
    /// </summary>
    public static readonly int EMPTY = 0x0004;
    /// <summary>
    /// Syntax flag, enables anystring (<code>@</code>).
    /// </summary>
    public static readonly int ANYSTRING = 0x0008;
    /// <summary>
    /// Syntax flag, enables named automata (<code>&lt;</code>identifier<code>&gt;</code>).
    /// </summary>
    public static readonly int AUTOMATON = 0x0010;
    /// <summary>
    /// Syntax flag, enables numerical intervals ( <code>&lt;<i>n</i>-<i>m</i>&gt;</code>).
    /// </summary>
    public static readonly int INTERVAL = 0x0020;
    /// <summary>
    /// Syntax flag, enables all optional regexp syntax.
    /// </summary>
    public static readonly int ALL = 0xff;
    /// <summary>
    /// Syntax flag, enables no optional regexp syntax.
    /// </summary>
    public static readonly int NONE = 0x0000;
    // -----  Matching flags ( > 0xff <= 0xffff )  ------
    /// <summary>
    /// Allows case insensitive matching of ASCII characters.
    /// </summary>
    public static readonly int ASCII_CASE_INSENSITIVE = 0x0100;
    // -----  Deprecated flags ( > 0xffff )  ------
    /// <summary>
    /// Allows regexp parsing of the complement (<code>~</code>).
    /// 
    /// <p>Note that processing the complement can require exponential time, but will be bounded by an
    /// internal limit. Regexes exceeding the limit will fail with TooComplexToDeterminizeException.
    /// </summary>
    /// <remarks>@deprecatedThis method will be removed in Lucene 11</remarks>
    public static readonly int DEPRECATED_COMPLEMENT = 0x10000;
    // Immutable parsed state
    /// <summary>
    /// The type of expression
    /// </summary>
    public readonly Kind kind;
    /// <summary>
    /// Child expressions held by a container type expression
    /// </summary>
    public readonly RegExp exp1, exp2;
    /// <summary>
    /// String expression
    /// </summary>
    public readonly string s;
    /// <summary>
    /// Character expression
    /// </summary>
    public readonly int c;
    /// <summary>
    /// Limits for repeatable type expressions
    /// </summary>
    public readonly int min, max, digits;
    /// <summary>
    /// Extents for range type expressions
    /// </summary>
    public readonly int from, to;
    // Parser variables
    private readonly string originalString;
    internal readonly int flags;
    internal int pos;
    /// <summary>
    /// Constructs new <code>RegExp</code> from a string. Same as <code>RegExp(s, ALL)</code>.
    /// </summary>
    /// <param name = "s">regexp string</param>
    /// <exception cref = "IllegalArgumentException">if an error occurred while parsing the regular expression</exception>
    public RegExp(string s) : this(s, ALL)
    {
    }

    /// <summary>
    /// Constructs new <code>RegExp</code> from a string.
    /// </summary>
    /// <param name = "s">regexp string</param>
    /// <param name = "syntax_flags">boolean 'or' of optional syntax constructs to be enabled</param>
    /// <exception cref = "IllegalArgumentException">if an error occurred while parsing the regular expression</exception>
    public RegExp(string s, int syntax_flags) : this(s, syntax_flags, 0)
    {
    }

    /// <summary>
    /// Constructs new <code>RegExp</code> from a string.
    /// </summary>
    /// <param name = "s">regexp string</param>
    /// <param name = "syntax_flags">boolean 'or' of optional syntax constructs to be enabled</param>
    /// <param name = "match_flags">boolean 'or' of match behavior options such as case insensitivity</param>
    /// <exception cref = "IllegalArgumentException">if an error occurred while parsing the regular expression</exception>
    public RegExp(string s, int syntax_flags, int match_flags)
    {
        if ((syntax_flags & ~DEPRECATED_COMPLEMENT) > ALL)
        {
            throw new ArgumentException("Illegal syntax flag");
        }

        if (match_flags > 0 && match_flags <= ALL)
        {
            throw new ArgumentException("Illegal match flag");
        }

        flags = syntax_flags | match_flags;
        originalString = s;
        RegExp e;
        if (s.Length() == 0)
            e = MakeString(flags, "");
        else
        {
            e = ParseUnionExp();
            if (pos < originalString.Length())
                throw new ArgumentException("end-of-string expected at position " + pos);
        }

        kind = e.kind;
        exp1 = e.exp1;
        exp2 = e.exp2;
        this.s = e.s;
        c = e.c;
        min = e.min;
        max = e.max;
        digits = e.digits;
        from = e.from;
        to = e.to;
    }

    internal RegExp(int flags, Kind kind, RegExp exp1, RegExp exp2, string s, int c, int min, int max, int digits, int from, int to)
    {
        this.originalString = null;
        this.kind = kind;
        this.flags = flags;
        this.exp1 = exp1;
        this.exp2 = exp2;
        this.s = s;
        this.c = c;
        this.min = min;
        this.max = max;
        this.digits = digits;
        this.from = from;
        this.to = to;
    }

    // Simplified construction of container nodes
    internal static RegExp NewContainerNode(int flags, Kind kind, RegExp exp1, RegExp exp2)
    {
        return new RegExp(flags, kind, exp1, exp2, null, 0, 0, 0, 0, 0, 0);
    }

    // Simplified construction of repeating nodes
    internal static RegExp NewRepeatingNode(int flags, Kind kind, RegExp exp, int min, int max)
    {
        return new RegExp(flags, kind, exp, null, null, 0, min, max, 0, 0, 0);
    }

    // Simplified construction of leaf nodes
    internal static RegExp NewLeafNode(int flags, Kind kind, string s, int c, int min, int max, int digits, int from, int to)
    {
        return new RegExp(flags, kind, null, null, s, c, min, max, digits, from, to);
    }

    /// <summary>
    /// Constructs new <code>Automaton</code> from this <code>RegExp</code>. Same as <code>
    /// toAutomaton(null)</code> (empty automaton map).
    /// </summary>
    public virtual Org.Apache.Lucene.Util.Automaton.Automaton ToAutomaton()
    {
        return ToAutomaton(null, null);
    }

    /// <summary>
    /// Constructs new <code>Automaton</code> from this <code>RegExp</code>.
    /// </summary>
    /// <param name = "automaton_provider">provider of automata for named identifiers</param>
    /// <exception cref = "IllegalArgumentException">if this regular expression uses a named identifier that is
    ///     not available from the automaton provider</exception>
    public virtual Org.Apache.Lucene.Util.Automaton.Automaton ToAutomaton(AutomatonProvider automaton_provider)
    {
        return ToAutomaton(null, automaton_provider);
    }

    /// <summary>
    /// Constructs new <code>Automaton</code> from this <code>RegExp</code>.
    /// </summary>
    /// <param name = "automata">a map from automaton identifiers to automata (of type <code>Automaton</code>).</param>
    /// <exception cref = "IllegalArgumentException">if this regular expression uses a named identifier that
    ///     does not occur in the automaton map</exception>
    public virtual Org.Apache.Lucene.Util.Automaton.Automaton ToAutomaton(Dictionary<string, Org.Apache.Lucene.Util.Automaton.Automaton> automata)
    {
        return ToAutomaton(automata, null);
    }

    private Org.Apache.Lucene.Util.Automaton.Automaton ToAutomaton(Dictionary<string, Org.Apache.Lucene.Util.Automaton.Automaton> automata, AutomatonProvider automaton_provider)
    {
        IList<Org.Apache.Lucene.Util.Automaton.Automaton> list;
        Org.Apache.Lucene.Util.Automaton.Automaton a = null;
        switch (kind)
        {
            case REGEXP_PRE_CLASS:
                RegExp expanded = ExpandPredefined();
                a = expanded.ToAutomaton(automata, automaton_provider);
                break;
            case REGEXP_UNION:
                list = new List();
                FindLeaves(exp1, Kind.REGEXP_UNION, list, automata, automaton_provider);
                FindLeaves(exp2, Kind.REGEXP_UNION, list, automata, automaton_provider);
                a = Operations.Union(list);
                break;
            case REGEXP_CONCATENATION:
                list = new List();
                FindLeaves(exp1, Kind.REGEXP_CONCATENATION, list, automata, automaton_provider);
                FindLeaves(exp2, Kind.REGEXP_CONCATENATION, list, automata, automaton_provider);
                a = Operations.Concatenate(list);
                break;
            case REGEXP_INTERSECTION:
                a = Operations.Intersection(exp1.ToAutomaton(automata, automaton_provider), exp2.ToAutomaton(automata, automaton_provider));
                break;
            case REGEXP_OPTIONAL:
                a = Operations.Optional(exp1.ToAutomaton(automata, automaton_provider));
                break;
            case REGEXP_REPEAT:
                a = Operations.Repeat(exp1.ToAutomaton(automata, automaton_provider));
                break;
            case REGEXP_REPEAT_MIN:
                a = exp1.ToAutomaton(automata, automaton_provider);
                a = Operations.Repeat(a, min);
                break;
            case REGEXP_REPEAT_MINMAX:
                a = exp1.ToAutomaton(automata, automaton_provider);
                a = Operations.Repeat(a, min, max);
                break;
            case REGEXP_COMPLEMENT:
                // we don't support arbitrary complement, just "negated character class"
                // this is just a list of characters (e.g. "a") or ranges (e.g. "b-d")
                a = exp1.ToAutomaton(automata, automaton_provider);
                a = Operations.Complement(a, int.MaxValue);
                break;
            case REGEXP_DEPRECATED_COMPLEMENT:
                // to ease transitions for users only, support arbitrary complement
                // but bounded by DEFAULT_DETERMINIZE_WORK_LIMIT: must not be configurable.
                a = exp1.ToAutomaton(automata, automaton_provider);
                a = Operations.Complement(a, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
                break;
            case REGEXP_CHAR:
                if (Check(ASCII_CASE_INSENSITIVE))
                {
                    a = ToCaseInsensitiveChar(c);
                }
                else
                {
                    a = Automata.MakeChar(c);
                }

                break;
            case REGEXP_CHAR_RANGE:
                a = Automata.MakeCharRange(from, to);
                break;
            case REGEXP_ANYCHAR:
                a = Automata.MakeAnyChar();
                break;
            case REGEXP_EMPTY:
                a = Automata.MakeEmpty();
                break;
            case REGEXP_STRING:
                if (Check(ASCII_CASE_INSENSITIVE))
                {
                    a = ToCaseInsensitiveString();
                }
                else
                {
                    a = Automata.MakeString(s);
                }

                break;
            case REGEXP_ANYSTRING:
                a = Automata.MakeAnyString();
                break;
            case REGEXP_AUTOMATON:
                Org.Apache.Lucene.Util.Automaton.Automaton aa = null;
                if (automata != null)
                {
                    aa = automata[s];
                }

                if (aa == null && automaton_provider != null)
                {
                    try
                    {
                        aa = automaton_provider.GetAutomaton(s);
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new ArgumentException(e);
                    }
                }

                if (aa == null)
                {
                    throw new ArgumentException("'" + s + "' not found");
                }

                a = aa;
                break;
            case REGEXP_INTERVAL:
                a = Automata.MakeDecimalInterval(min, max, digits);
                break;
        }

        return a;
    }

    private Org.Apache.Lucene.Util.Automaton.Automaton ToCaseInsensitiveChar(int codepoint)
    {
        Org.Apache.Lucene.Util.Automaton.Automaton case1 = Automata.MakeChar(codepoint);
        // For now we only work with ASCII characters
        if (codepoint > 128)
        {
            return case1;
        }

        int altCase = Character.IsLowerCase(codepoint) ? Character.ToUpperCase(codepoint) : Character.ToLowerCase(codepoint);
        Org.Apache.Lucene.Util.Automaton.Automaton result;
        if (altCase != codepoint)
        {
            result = Operations.Union(case1, Automata.MakeChar(altCase));
        }
        else
        {
            result = case1;
        }

        return result;
    }

    private Org.Apache.Lucene.Util.Automaton.Automaton ToCaseInsensitiveString()
    {
        IList<Org.Apache.Lucene.Util.Automaton.Automaton> list = new List();
        IEnumerator<int> iter = s.CodePoints().GetEnumerator();
        while (iter.HasNext())
        {
            list.Add(ToCaseInsensitiveChar(iter.Next()));
        }

        return Operations.Concatenate(list);
    }

    private void FindLeaves(RegExp exp, Kind kind, IList<Org.Apache.Lucene.Util.Automaton.Automaton> list, Dictionary<string, Org.Apache.Lucene.Util.Automaton.Automaton> automata, AutomatonProvider automaton_provider)
    {
        if (exp.kind == kind)
        {
            FindLeaves(exp.exp1, kind, list, automata, automaton_provider);
            FindLeaves(exp.exp2, kind, list, automata, automaton_provider);
        }
        else
        {
            list.Add(exp.ToAutomaton(automata, automaton_provider));
        }
    }

    /// <summary>
    /// The string that was used to construct the regex. Compare to toString.
    /// </summary>
    public virtual string GetOriginalString()
    {
        return originalString;
    }

    /// <summary>
    /// Constructs string from parsed regular expression.
    /// </summary>
    public override string ToString()
    {
        StringBuilder b = new StringBuilder();
        ToStringBuilder(b);
        return b.ToString();
    }

    internal virtual void ToStringBuilder(StringBuilder b)
    {
        switch (kind)
        {
            case REGEXP_UNION:
                b.Append("(");
                exp1.ToStringBuilder(b);
                b.Append("|");
                exp2.ToStringBuilder(b);
                b.Append(")");
                break;
            case REGEXP_CONCATENATION:
                exp1.ToStringBuilder(b);
                exp2.ToStringBuilder(b);
                break;
            case REGEXP_INTERSECTION:
                b.Append("(");
                exp1.ToStringBuilder(b);
                b.Append("&");
                exp2.ToStringBuilder(b);
                b.Append(")");
                break;
            case REGEXP_OPTIONAL:
                b.Append("(");
                exp1.ToStringBuilder(b);
                b.Append(")?");
                break;
            case REGEXP_REPEAT:
                b.Append("(");
                exp1.ToStringBuilder(b);
                b.Append(")*");
                break;
            case REGEXP_REPEAT_MIN:
                b.Append("(");
                exp1.ToStringBuilder(b);
                b.Append("){").Append(min).Append(",}");
                break;
            case REGEXP_REPEAT_MINMAX:
                b.Append("(");
                exp1.ToStringBuilder(b);
                b.Append("){").Append(min).Append(",").Append(max).Append("}");
                break;
            case REGEXP_COMPLEMENT:
            case REGEXP_DEPRECATED_COMPLEMENT:
                b.Append("~(");
                exp1.ToStringBuilder(b);
                b.Append(")");
                break;
            case REGEXP_CHAR:
                b.Append("\\").AppendCodePoint(c);
                break;
            case REGEXP_CHAR_RANGE:
                b.Append("[\\").AppendCodePoint(from).Append("-\\").AppendCodePoint(to).Append("]");
                break;
            case REGEXP_ANYCHAR:
                b.Append(".");
                break;
            case REGEXP_EMPTY:
                b.Append("#");
                break;
            case REGEXP_STRING:
                b.Append("\"").Append(s).Append("\"");
                break;
            case REGEXP_ANYSTRING:
                b.Append("@");
                break;
            case REGEXP_AUTOMATON:
                b.Append("<").Append(s).Append(">");
                break;
            case REGEXP_INTERVAL:
                string s1 = Convert.ToString(min);
                string s2 = Convert.ToString(max);
                b.Append("<");
                if (digits > 0)
                    for (int i = s1.Length(); i < digits; i++)
                        b.Append('0');
                b.Append(s1).Append("-");
                if (digits > 0)
                    for (int i = s2.Length(); i < digits; i++)
                        b.Append('0');
                b.Append(s2).Append(">");
                break;
            case REGEXP_PRE_CLASS:
                b.Append("\\").AppendCodePoint(from);
                break;
        }
    }

    /// <summary>
    /// Like to string, but more verbose (shows the higherchy more clearly).
    /// </summary>
    public virtual string ToStringTree()
    {
        StringBuilder b = new StringBuilder();
        ToStringTree(b, "");
        return b.ToString();
    }

    internal virtual void ToStringTree(StringBuilder b, string indent)
    {
        switch (kind)
        {
            case REGEXP_UNION:
            case REGEXP_CONCATENATION:
            case REGEXP_INTERSECTION:
                b.Append(indent);
                b.Append(kind);
                b.Append('\n');
                exp1.ToStringTree(b, indent + "  ");
                exp2.ToStringTree(b, indent + "  ");
                break;
            case REGEXP_OPTIONAL:
            case REGEXP_REPEAT:
            case REGEXP_COMPLEMENT:
            case REGEXP_DEPRECATED_COMPLEMENT:
                b.Append(indent);
                b.Append(kind);
                b.Append('\n');
                exp1.ToStringTree(b, indent + "  ");
                break;
            case REGEXP_REPEAT_MIN:
                b.Append(indent);
                b.Append(kind);
                b.Append(" min=");
                b.Append(min);
                b.Append('\n');
                exp1.ToStringTree(b, indent + "  ");
                break;
            case REGEXP_REPEAT_MINMAX:
                b.Append(indent);
                b.Append(kind);
                b.Append(" min=");
                b.Append(min);
                b.Append(" max=");
                b.Append(max);
                b.Append('\n');
                exp1.ToStringTree(b, indent + "  ");
                break;
            case REGEXP_CHAR:
                b.Append(indent);
                b.Append(kind);
                b.Append(" char=");
                b.AppendCodePoint(c);
                b.Append('\n');
                break;
            case REGEXP_PRE_CLASS:
                b.Append(indent);
                b.Append(kind);
                b.Append(" class=\\");
                b.AppendCodePoint(from);
                b.Append('\n');
                break;
            case REGEXP_CHAR_RANGE:
                b.Append(indent);
                b.Append(kind);
                b.Append(" from=");
                b.AppendCodePoint(from);
                b.Append(" to=");
                b.AppendCodePoint(to);
                b.Append('\n');
                break;
            case REGEXP_ANYCHAR:
            case REGEXP_EMPTY:
                b.Append(indent);
                b.Append(kind);
                b.Append('\n');
                break;
            case REGEXP_STRING:
                b.Append(indent);
                b.Append(kind);
                b.Append(" string=");
                b.Append(s);
                b.Append('\n');
                break;
            case REGEXP_ANYSTRING:
                b.Append(indent);
                b.Append(kind);
                b.Append('\n');
                break;
            case REGEXP_AUTOMATON:
                b.Append(indent);
                b.Append(kind);
                b.Append('\n');
                break;
            case REGEXP_INTERVAL:
                b.Append(indent);
                b.Append(kind);
                string s1 = Convert.ToString(min);
                string s2 = Convert.ToString(max);
                b.Append("<");
                if (digits > 0)
                    for (int i = s1.Length(); i < digits; i++)
                        b.Append('0');
                b.Append(s1).Append("-");
                if (digits > 0)
                    for (int i = s2.Length(); i < digits; i++)
                        b.Append('0');
                b.Append(s2).Append(">");
                b.Append('\n');
                break;
        }
    }

    /// <summary>
    /// Returns set of automaton identifiers that occur in this regular expression.
    /// </summary>
    public virtual HashSet<string> GetIdentifiers()
    {
        HashSet<string> set = new HashSet();
        GetIdentifiers(set);
        return set;
    }

    internal virtual void GetIdentifiers(HashSet<string> set)
    {
        switch (kind)
        {
            case REGEXP_UNION:
            case REGEXP_CONCATENATION:
            case REGEXP_INTERSECTION:
                exp1.GetIdentifiers(set);
                exp2.GetIdentifiers(set);
                break;
            case REGEXP_OPTIONAL:
            case REGEXP_REPEAT:
            case REGEXP_REPEAT_MIN:
            case REGEXP_REPEAT_MINMAX:
            case REGEXP_COMPLEMENT:
            case REGEXP_DEPRECATED_COMPLEMENT:
                exp1.GetIdentifiers(set);
                break;
            case REGEXP_AUTOMATON:
                set.Add(s);
                break;
            case REGEXP_ANYCHAR:
            case REGEXP_ANYSTRING:
            case REGEXP_CHAR:
            case REGEXP_CHAR_RANGE:
            case REGEXP_EMPTY:
            case REGEXP_INTERVAL:
            case REGEXP_PRE_CLASS:
            case REGEXP_STRING:
            default:
                break;
        }
    }

    internal static RegExp MakeUnion(int flags, RegExp exp1, RegExp exp2)
    {
        return NewContainerNode(flags, Kind.REGEXP_UNION, exp1, exp2);
    }

    internal static RegExp MakeConcatenation(int flags, RegExp exp1, RegExp exp2)
    {
        if ((exp1.kind == Kind.REGEXP_CHAR || exp1.kind == Kind.REGEXP_STRING) && (exp2.kind == Kind.REGEXP_CHAR || exp2.kind == Kind.REGEXP_STRING))
            return MakeString(flags, exp1, exp2);
        RegExp rexp1, rexp2;
        if (exp1.kind == Kind.REGEXP_CONCATENATION && (exp1.exp2.kind == Kind.REGEXP_CHAR || exp1.exp2.kind == Kind.REGEXP_STRING) && (exp2.kind == Kind.REGEXP_CHAR || exp2.kind == Kind.REGEXP_STRING))
        {
            rexp1 = exp1.exp1;
            rexp2 = MakeString(flags, exp1.exp2, exp2);
        }
        else if ((exp1.kind == Kind.REGEXP_CHAR || exp1.kind == Kind.REGEXP_STRING) && exp2.kind == Kind.REGEXP_CONCATENATION && (exp2.exp1.kind == Kind.REGEXP_CHAR || exp2.exp1.kind == Kind.REGEXP_STRING))
        {
            rexp1 = MakeString(flags, exp1, exp2.exp1);
            rexp2 = exp2.exp2;
        }
        else
        {
            rexp1 = exp1;
            rexp2 = exp2;
        }

        return NewContainerNode(flags, Kind.REGEXP_CONCATENATION, rexp1, rexp2);
    }

    private static RegExp MakeString(int flags, RegExp exp1, RegExp exp2)
    {
        StringBuilder b = new StringBuilder();
        if (exp1.kind == Kind.REGEXP_STRING)
            b.Append(exp1.s);
        else
            b.AppendCodePoint(exp1.c);
        if (exp2.kind == Kind.REGEXP_STRING)
            b.Append(exp2.s);
        else
            b.AppendCodePoint(exp2.c);
        return MakeString(flags, b.ToString());
    }

    internal static RegExp MakeIntersection(int flags, RegExp exp1, RegExp exp2)
    {
        return NewContainerNode(flags, Kind.REGEXP_INTERSECTION, exp1, exp2);
    }

    internal static RegExp MakeOptional(int flags, RegExp exp)
    {
        return NewContainerNode(flags, Kind.REGEXP_OPTIONAL, exp, null);
    }

    internal static RegExp MakeRepeat(int flags, RegExp exp)
    {
        return NewContainerNode(flags, Kind.REGEXP_REPEAT, exp, null);
    }

    internal static RegExp MakeRepeat(int flags, RegExp exp, int min)
    {
        return NewRepeatingNode(flags, Kind.REGEXP_REPEAT_MIN, exp, min, 0);
    }

    internal static RegExp MakeRepeat(int flags, RegExp exp, int min, int max)
    {
        return NewRepeatingNode(flags, Kind.REGEXP_REPEAT_MINMAX, exp, min, max);
    }

    internal static RegExp MakeComplement(int flags, RegExp exp)
    {
        return NewContainerNode(flags, Kind.REGEXP_COMPLEMENT, exp, null);
    }

    /// <summary>
    /// Creates node that will compute complement of arbitrary expression.
    /// </summary>
    /// <remarks>@deprecatedWill be removed in Lucene 11</remarks>
    [Obsolete("Obsolete")]
    internal static RegExp MakeDeprecatedComplement(int flags, RegExp exp)
    {
        return NewContainerNode(flags, Kind.REGEXP_DEPRECATED_COMPLEMENT, exp, null);
    }

    internal static RegExp MakeChar(int flags, int c)
    {
        return NewLeafNode(flags, Kind.REGEXP_CHAR, null, c, 0, 0, 0, 0, 0);
    }

    internal static RegExp MakeCharRange(int flags, int from, int to)
    {
        if (from > to)
            throw new ArgumentException("invalid range: from (" + from + ") cannot be > to (" + to + ")");
        return NewLeafNode(flags, Kind.REGEXP_CHAR_RANGE, null, 0, 0, 0, 0, from, to);
    }

    internal static RegExp MakeAnyChar(int flags)
    {
        return NewContainerNode(flags, Kind.REGEXP_ANYCHAR, null, null);
    }

    internal static RegExp MakeEmpty(int flags)
    {
        return NewContainerNode(flags, Kind.REGEXP_EMPTY, null, null);
    }

    internal static RegExp MakeString(int flags, string s)
    {
        return NewLeafNode(flags, Kind.REGEXP_STRING, s, 0, 0, 0, 0, 0, 0);
    }

    internal static RegExp MakeAnyString(int flags)
    {
        return NewContainerNode(flags, Kind.REGEXP_ANYSTRING, null, null);
    }

    internal static RegExp MakeAutomaton(int flags, string s)
    {
        return NewLeafNode(flags, Kind.REGEXP_AUTOMATON, s, 0, 0, 0, 0, 0, 0);
    }

    internal static RegExp MakeInterval(int flags, int min, int max, int digits)
    {
        return NewLeafNode(flags, Kind.REGEXP_INTERVAL, null, 0, min, max, digits, 0, 0);
    }

    private bool Peek(string s)
    {
        return More() && s.IndexOf(originalString.CodePointAt(pos)) != -1;
    }

    private bool Match(int c)
    {
        if (pos >= originalString.Length())
            return false;
        if (originalString.CodePointAt(pos) == c)
        {
            pos += Character.CharCount(c);
            return true;
        }

        return false;
    }

    private bool More()
    {
        return pos < originalString.Length();
    }

    private int Next()
    {
        if (!More())
            throw new ArgumentException("unexpected end-of-string");
        int ch = originalString.CodePointAt(pos);
        pos += Character.CharCount(ch);
        return ch;
    }

    private bool Check(int flag)
    {
        return (flags & flag) != 0;
    }

    internal RegExp ParseUnionExp()
    {
        return IterativeParseExp(this.ParseInterExp(), (() => Match('|')), RegExp.MakeUnion());
    }

    internal RegExp ParseInterExp()
    {
        return IterativeParseExp(this.ParseConcatExp(), (() => Check(INTERSECTION) && Match('&')), RegExp.MakeIntersection());
    }

    internal RegExp ParseConcatExp()
    {
        return IterativeParseExp(this.ParseRepeatExp(), (() => (More() && !Peek(")|") && (!Check(INTERSECTION) || !Peek("&")))), RegExp.MakeConcatenation());
    }

    /// <summary>
    /// Custom Functional Interface for a Supplying methods with signature of RegExp(int int1, RegExp
    /// exp1, RegExp exp2)
    /// </summary>
    private interface MakeRegexGroup
    {
        RegExp Get(int int1, RegExp exp1, RegExp exp2);
    }

    internal RegExp IterativeParseExp(Func<RegExp> gather, Func<boolean> stop, MakeRegexGroup associativeReduce)
    {
        RegExp result = gather.Get();
        while (stop.GetAsBoolean() == true)
        {
            RegExp e = gather.Get();
            result = associativeReduce.Get(flags, result, e);
        }

        return result;
    }

    internal RegExp ParseRepeatExp()
    {
        RegExp e = ParseComplExp();
        while (Peek("?*+{"))
        {
            if (Match('?'))
                e = MakeOptional(flags, e);
            else if (Match('*'))
                e = MakeRepeat(flags, e);
            else if (Match('+'))
                e = MakeRepeat(flags, e, 1);
            else if (Match('{'))
            {
                int start = pos;
                while (Peek("0123456789"))
                    Next();
                if (start == pos)
                    throw new ArgumentException("integer expected at position " + pos);
                int n = int.Parse(originalString.Substring(start, pos));
                int m = -1;
                if (Match(','))
                {
                    start = pos;
                    while (Peek("0123456789"))
                        Next();
                    if (start != pos)
                        m = int.Parse(originalString.Substring(start, pos));
                }
                else
                    m = n;
                if (!Match('}'))
                    throw new ArgumentException("expected '}' at position " + pos);
                if (m != -1 && n > m)
                {
                    throw new ArgumentException("invalid repetition range(out of order): " + n + ".." + m);
                }

                if (m == -1)
                    e = MakeRepeat(flags, e, n);
                else
                    e = MakeRepeat(flags, e, n, m);
            }
        }

        return e;
    }

    internal RegExp ParseComplExp()
    {
        if (Check(DEPRECATED_COMPLEMENT) && Match('~'))
            return MakeDeprecatedComplement(flags, ParseComplExp());
        else
            return ParseCharClassExp();
    }

    internal RegExp ParseCharClassExp()
    {
        if (Match('['))
        {
            bool negate = false;
            if (Match('^'))
                negate = true;
            RegExp e = ParseCharClasses();
            if (negate)
                e = MakeIntersection(flags, MakeAnyChar(flags), MakeComplement(flags, e));
            if (!Match(']'))
                throw new ArgumentException("expected ']' at position " + pos);
            return e;
        }
        else
            return ParseSimpleExp();
    }

    internal RegExp ParseCharClasses()
    {
        RegExp e = ParseCharClass();
        while (More() && !Peek("]"))
            e = MakeUnion(flags, e, ParseCharClass());
        return e;
    }

    internal RegExp ParseCharClass()
    {
        RegExp predefinedExp = MatchPredefinedCharacterClass();
        if (predefinedExp != null)
        {
            return predefinedExp;
        }

        int c = ParseCharExp();
        if (Match('-'))
            return MakeCharRange(flags, c, ParseCharExp());
        else
            return MakeChar(flags, c);
    }

    internal virtual RegExp ExpandPredefined()
    {
        // See https://docs.oracle.com/javase/tutorial/essential/regex/pre_char_classes.html
        switch (from)
        {
            case 'd':
                // digit
                return new RegExp("[0-9]");
            case 'D':
                // non-digit
                return new RegExp("[^0-9]");
            case 's':
                // whitespace
                return new RegExp("[ \t\n\r]");
            case 'S':
                // non-whitespace
                return new RegExp("[^\\s]");
            case 'w':
                // word
                return new RegExp("[a-zA-Z_0-9]");
            case 'W':
                // non-word
                return new RegExp("[^\\w]");
            default:
                throw new ArgumentException("invalid character class " + from);
                break;
        }
    }

    internal RegExp MatchPredefinedCharacterClass()
    {
        // See https://docs.oracle.com/javase/tutorial/essential/regex/pre_char_classes.html
        if (Match('\\'))
        {
            if (Peek("dDwWsS"))
            {
                return NewLeafNode(flags, Kind.REGEXP_PRE_CLASS, null, 0, 0, 0, 0, Next(), 0);
            }

            if (Peek("\\"))
            {
                return MakeChar(flags, Next());
            }

            // From https://docs.oracle.com/javase/8/docs/api/java/util/regex/Pattern.html#bs
            // "It is an error to use a backslash prior to any alphabetic character that does not denote
            // an escaped
            // construct;"
            if (Peek("abcefghijklmnopqrtuvxyz") || Peek("ABCEFGHIJKLMNOPQRTUVXYZ"))
            {
                throw new ArgumentException("invalid character class \\" + Next());
            }
        }

        return null;
    }

    internal RegExp ParseSimpleExp()
    {
        if (Match('.'))
            return MakeAnyChar(flags);
        else if (Check(EMPTY) && Match('#'))
            return MakeEmpty(flags);
        else if (Check(ANYSTRING) && Match('@'))
            return MakeAnyString(flags);
        else if (Match('"'))
        {
            int start = pos;
            while (More() && !Peek("\""))
                Next();
            if (!Match('"'))
                throw new ArgumentException("expected '\"' at position " + pos);
            return MakeString(flags, originalString.Substring(start, pos - 1));
        }
        else if (Match('('))
        {
            if (Match(')'))
                return MakeString(flags, "");
            RegExp e = ParseUnionExp();
            if (!Match(')'))
                throw new ArgumentException("expected ')' at position " + pos);
            return e;
        }
        else if ((Check(AUTOMATON) || Check(INTERVAL)) && Match('<'))
        {
            int start = pos;
            while (More() && !Peek(">"))
                Next();
            if (!Match('>'))
                throw new ArgumentException("expected '>' at position " + pos);
            string s = originalString.Substring(start, pos - 1);
            int i = s.IndexOf('-');
            if (i == -1)
            {
                if (!Check(AUTOMATON))
                    throw new ArgumentException("interval syntax error at position " + (pos - 1));
                return MakeAutomaton(flags, s);
            }
            else
            {
                if (!Check(INTERVAL))
                    throw new ArgumentException("illegal identifier at position " + (pos - 1));
                try
                {
                    if (i == 0 || i == s.Length() - 1 || i != s.LastIndexOf('-'))
                        throw new NumberFormatException();
                    string smin = s.Substring(0, i);
                    string smax = s.Substring(i + 1);
                    int imin = int.Parse(smin);
                    int imax = int.Parse(smax);
                    int digits;
                    if (smin.Length() == smax.Length())
                        digits = smin.Length();
                    else
                        digits = 0;
                    if (imin > imax)
                    {
                        int t = imin;
                        imin = imax;
                        imax = t;
                    }

                    return MakeInterval(flags, imin, imax, digits);
                }
                catch (NumberFormatException e)
                {
                    throw new ArgumentException("interval syntax error at position " + (pos - 1), e);
                }
            }
        }
        else
        {
            RegExp predefined = MatchPredefinedCharacterClass();
            if (predefined != null)
            {
                return predefined;
            }

            return MakeChar(flags, ParseCharExp());
        }
    }

    internal int ParseCharExp()
    {
        Match('\\');
        return Next();
    }
}