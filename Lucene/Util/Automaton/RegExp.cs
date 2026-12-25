using System.Diagnostics;
using System.Globalization;
using System.Text;
using Lucene.Internal.Hppc;

namespace Lucene.Util.Automaton;

/// <summary>
/// <para>
/// Regular Expression extension to <c>Automaton</c>.
/// </para>
/// <para>
/// Regular expressions are built from the following abstract syntax:
///
/// <para><b>description of regular expression grammar</b></para>
/// </para>
/// <list type="table">
/// <item>
/// <term><i>regexp</i></term>
/// <description>::=</description>
/// <description><i>unionexp</i></description>
/// <description></description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description></description>
/// <description></description>
/// <description></description>
/// </item>
/// <item>
/// <term><i>unionexp</i></term>
/// <description>::=</description>
/// <description><i>interexp</i> <c>&lt;b&gt;|&lt;/b&gt;</c> <i>unionexp</i></description>
/// <description>(union)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><i>interexp</i></description>
/// <description></description>
/// <description></description>
/// </item>
/// <item>
/// <term><i>interexp</i></term>
/// <description>::=</description>
/// <description><i>concatexp</i> <c>&lt;b&gt;&amp;&lt;/b&gt;</c> <i>interexp</i></description>
/// <description>(intersection)</description>
/// <description>&lt;small&gt;[OPTIONAL]&lt;/small&gt;</description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><i>concatexp</i></description>
/// <description></description>
/// <description></description>
/// </item>
/// <item>
/// <term><i>concatexp</i></term>
/// <description>::=</description>
/// <description><i>repeatexp</i> <i>concatexp</i></description>
/// <description>(concatenation)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><i>repeatexp</i></description>
/// <description></description>
/// <description></description>
/// </item>
/// <item>
/// <term><i>repeatexp</i></term>
/// <description>::=</description>
/// <description><i>repeatexp</i> <c>&lt;b&gt;?&lt;/b&gt;</c></description>
/// <description>(zero or one occurrence)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><i>repeatexp</i> <c>&lt;b&gt;*&lt;/b&gt;</c></description>
/// <description>(zero or more occurrences)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><i>repeatexp</i> <c>&lt;b&gt;+&lt;/b&gt;</c></description>
/// <description>(one or more occurrences)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><i>repeatexp</i> <c>&lt;b&gt;{&lt;/b&gt;&lt;i&gt;n&lt;/i&gt;&lt;b&gt;}&lt;/b&gt;</c></description>
/// <description>(<c>&lt;i&gt;n&lt;/i&gt;</c> occurrences)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><i>repeatexp</i> <c>&lt;b&gt;{&lt;/b&gt;&lt;i&gt;n&lt;/i&gt;&lt;b&gt;,}&lt;/b&gt;</c></description>
/// <description>(<c>&lt;i&gt;n&lt;/i&gt;</c> or more occurrences)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><i>repeatexp</i> <c>&lt;b&gt;{&lt;/b&gt;&lt;i&gt;n&lt;/i&gt;&lt;b&gt;,&lt;/b&gt;&lt;i&gt;m&lt;/i&gt;&lt;b&gt;}&lt;/b&gt;</c></description>
/// <description>(<c>&lt;i&gt;n&lt;/i&gt;</c> to <c>&lt;i&gt;m&lt;/i&gt;</c> occurrences, including both)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><i>complexp</i></description>
/// <description></description>
/// <description></description>
/// </item>
/// <item>
/// <term><i>charclassexp</i></term>
/// <description>::=</description>
/// <description><c>&lt;b&gt;[&lt;/b&gt;</c> <i>charclasses</i> <c>&lt;b&gt;]&lt;/b&gt;</c></description>
/// <description>(character class)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;[^&lt;/b&gt;</c> <i>charclasses</i> <c>&lt;b&gt;]&lt;/b&gt;</c></description>
/// <description>(negated character class)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><i>simpleexp</i></description>
/// <description></description>
/// <description></description>
/// </item>
/// <item>
/// <term><i>charclasses</i></term>
/// <description>::=</description>
/// <description><i>charclass</i> <i>charclasses</i></description>
/// <description></description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><i>charclass</i></description>
/// <description></description>
/// <description></description>
/// </item>
/// <item>
/// <term><i>charclass</i></term>
/// <description>::=</description>
/// <description><i>charexp</i> <c>&lt;b&gt;-&lt;/b&gt;</c> <i>charexp</i></description>
/// <description>(character range, including end-points)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><i>charexp</i></description>
/// <description></description>
/// <description></description>
/// </item>
/// <item>
/// <term><i>simpleexp</i></term>
/// <description>::=</description>
/// <description><i>charexp</i></description>
/// <description></description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;.&lt;/b&gt;</c></description>
/// <description>(any single character)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;#&lt;/b&gt;</c></description>
/// <description>(the empty language)</description>
/// <description>&lt;small&gt;[OPTIONAL]&lt;/small&gt;</description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;@&lt;/b&gt;</c></description>
/// <description>(any string)</description>
/// <description>&lt;small&gt;[OPTIONAL]&lt;/small&gt;</description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;"&lt;/b&gt;</c> &lt;Unicode string without double-quotes&gt;  <c>&lt;b&gt;"&lt;/b&gt;</c></description>
/// <description>(a string)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;(&lt;/b&gt;</c> <c>&lt;b&gt;)&lt;/b&gt;</c></description>
/// <description>(the empty string)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;(&lt;/b&gt;</c> <i>unionexp</i> <c>&lt;b&gt;)&lt;/b&gt;</c></description>
/// <description>(precedence override)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;&lt;&lt;/b&gt;</c> &lt;identifier&gt; <c>&lt;b&gt;&gt;&lt;/b&gt;</c></description>
/// <description>(named automaton)</description>
/// <description>&lt;small&gt;[OPTIONAL]&lt;/small&gt;</description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;&lt;&lt;/b&gt;&lt;i&gt;n&lt;/i&gt;-&lt;i&gt;m&lt;/i&gt;&lt;b&gt;&gt;&lt;/b&gt;</c></description>
/// <description>(numerical interval)</description>
/// <description>&lt;small&gt;[OPTIONAL]&lt;/small&gt;</description>
/// </item>
/// <item>
/// <term><i>charexp</i></term>
/// <description>::=</description>
/// <description>&lt;Unicode character&gt;</description>
/// <description>(a single non-reserved character)</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;\d&lt;/b&gt;</c></description>
/// <description>(a digit [0-9])</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;\D&lt;/b&gt;</c></description>
/// <description>(a non-digit [^0-9])</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;\s&lt;/b&gt;</c></description>
/// <description>(whitespace [ \t\n\r])</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;\S&lt;/b&gt;</c></description>
/// <description>(non whitespace [^\s])</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;\w&lt;/b&gt;</c></description>
/// <description>(a word character [a-zA-Z_0-9])</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;\W&lt;/b&gt;</c></description>
/// <description>(a non word character [^\w])</description>
/// <description></description>
/// </item>
/// <item>
/// <term></term>
/// <description>|</description>
/// <description><c>&lt;b&gt;\&lt;/b&gt;</c> &lt;Unicode character&gt;</description>
/// <description>(a single character)</description>
/// <description></description>
/// </item>
/// </list>
/// <para>
/// The productions marked &lt;small&gt;[OPTIONAL]&lt;/small&gt; are only allowed if specified by the syntax
/// flags passed to the <c>RegExp</c> constructor. The reserved characters used in the
/// (enabled) syntax must be escaped with backslash (<c>&lt;b&gt;\&lt;/b&gt;</c>) or double-quotes (<c>&lt;b&gt;"..."&lt;/b&gt;</c>). (In contrast to other regexp syntaxes, this is required also in character
/// classes.) Be aware that dash (<c>&lt;b&gt;-&lt;/b&gt;</c>) has a special meaning in <i>charclass</i>
/// expressions. An identifier is a string not containing right angle bracket (<c>&lt;b&gt;&gt;&lt;/b&gt;</c>) or dash (<c>&lt;b&gt;-&lt;/b&gt;</c>). Numerical intervals are specified by non-negative
/// decimal integers and include both end points, and if <c>&lt;i&gt;n&lt;/i&gt;</c> and <c>&lt;i&gt;m&lt;/i&gt;</c> have the same number of digits, then the conforming strings must have that length (i.e.
/// prefixed by 0's).
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
[DebuggerDisplay("{ToDebugString()}")]
public class RegExp
{
    // -----  Syntax flags ( <= 0xff )  ------
    /// <summary>
    /// Syntax flag, enables intersection (<c>&amp;</c>).
    /// </summary>
    public static readonly int Intersection = 0x0001;
    /// <summary>
    /// Syntax flag, enables empty language (<c>#</c>).
    /// </summary>
    public static readonly int Empty = 0x0004;
    /// <summary>
    /// Syntax flag, enables anystring (<c>@</c>).
    /// </summary>
    public static readonly int Anystring = 0x0008;
    /// <summary>
    /// Syntax flag, enables named automata (<c>&lt;</c>identifier<c>&gt;</c>).
    /// </summary>
    public static readonly int Automaton = 0x0010;
    /// <summary>
    /// Syntax flag, enables numerical intervals ( <c>&lt;&lt;i&gt;n&lt;/i&gt;-&lt;i&gt;m&lt;/i&gt;&gt;</c>).
    /// </summary>
    public static readonly int Interval = 0x0020;
    /// <summary>
    /// Syntax flag, enables all optional regexp syntax.
    /// </summary>
    public static readonly int All = 0xff;
    /// <summary>
    /// Syntax flag, enables no optional regexp syntax.
    /// </summary>
    public static readonly int None = 0x0000;
    // -----  Matching flags ( > 0xff <= 0xffff )  ------
    /// <summary>
    /// Bit of the removed <c>ASCII_CASE_INSENSITIVE</c> flag. It is not usable any more but stays
    /// reserved so that passing it as a raw value fails loudly instead of being silently ignored.
    /// </summary>
    private static readonly int RemovedAsciiCaseInsensitive = 0x0100;
    /// <summary>
    /// <para>
    /// Allows case-insensitive matching of most Unicode characters.
    /// </para>
    /// <para>
    /// In general the attempt is to reach parity with <c>java.util.regex.Pattern</c>
    /// Pattern.CaseInsensitive and Pattern.UNICODE_CASE flags when doing a case-insensitive match. We
    /// support common case folding in addition to simple case folding as defined by the common (C) and
    /// simple (S) mappings in https://www.unicode.org/Public/16.0.0/ucd/CaseFolding.txt. This is in
    /// line with <c>java.util.regex.Pattern</c> and means characters like those representing the
    /// Greek symbol sigma (Σ, σ, ς) will all match one another despite σ and ς both being lowercase
    /// characters as detailed here: https://www.unicode.org/Public/UCD/latest/ucd/SpecialCasing.txt.
    /// </para>
    /// <para>
    /// Some Unicode characters are difficult to correctly decode casing. In some cases Java's
    /// String class correctly handles decoding these but Java's <c>java.util.regex.Pattern</c> class
    /// does not. We make only a best effort to maintaining consistency with <c>java.util.regex.Pattern</c> and there may be differences.
    /// </para>
    /// <para>
    /// There are three known special classes of these characters:
    /// </para>
    /// <list type="bullet">
    /// <item><description>1. the set of characters whose casing matches across multiple characters such as the
    ///       Greek sigma character mentioned above (Σ, σ, ς); we support these; notably some of these
    ///       characters fall into the ASCII range and so will behave differently when this flag is
    ///       enabled</description></item>
    /// <item><description>2. the set of characters that are neither in an upper nor lower case stable state and can
    ///       be both uppercased and lowercased from their current code point such as ǅ which when
    ///       uppercased produces Ǆ and when lowercased produces ǆ; we support these</description></item>
    /// <item><description>3. the set of characters that when uppercased produce more than 1 character. For
    ///       performance reasons we ignore characters for now, which is consistent with <c>java.util.regex.Pattern</c></description></item>
    /// </list>
    /// <para>
    /// Sometimes these classes of character will overlap; if a character is in both class 3 and any
    /// other case listed above it is ignored; this is consistent with <c>java.util.regex.Pattern</c>
    /// and C,S,T mappings in https://www.unicode.org/Public/16.0.0/ucd/CaseFolding.txt. Support for
    /// class 3 is only available with full (F) mappings, which is not supported. For instance: this
    /// character ῼ will match it's lowercase form ῳ but not it's uppercase form: ΩΙ
    /// </para>
    /// <para>
    /// Class 3 characters that when uppercased generate multiple characters such as ﬗ (0xFB17)
    /// which when uppercased produces ՄԽ (code points: 0x0544 0x053D) and are therefore ignored;
    /// however, lowercase matching on these values is supported: 0x00DF, 0x0130, 0x0149, 0x01F0,
    /// 0x0390, 0x03B0, 0x0587, 0x1E96-0x1E9A, 0x1F50, 0x1F52, 0x1F54, 0x1F56, 0x1F80-0x1FAF,
    /// 0x1FB2-0x1FB4, 0x1FB6, 0x1FB7, 0x1FBC, 0x1FC2-0x1FC4, 0x1FC6, 0x1FC7, 0x1FCC, 0x1FD2, 0x1FD3,
    /// 0x1FD6, 0x1FD7, 0x1FE2-0x1FE4, 0x1FE6, 0x1FE7, 0x1FF2-0x1FF4, 0x1FF6, 0x1FF7, 0x1FFC,
    /// 0xFB00-0xFB06, 0xFB13-0xFB17
    /// </para>
    /// </summary>
    public static readonly int CaseInsensitive = 0x0200;
    /// <summary>
    /// <para>
    /// Similar to <see cref="CaseInsensitive"/> but for character class ranges.
    /// </para>
    /// <para>
    /// This flag allows ranges such as <c>[a-z]</c> to match <c>A</c>, but may result in
    /// performance costs during parsing.
    /// </para>
    /// </summary>
    public static readonly int CaseInsensitiveRange = 0x0400;
    // Immutable parsed state
    /// <summary>
    /// The type of expression
    /// </summary>
    public readonly RegExpKind kind;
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
    public readonly int[] from, to;
    // Parser variables
    private readonly string originalString;
    internal readonly int flags;
    internal int pos;
    /// <summary>
    /// Constructs new <c>RegExp</c> from a string. Same as <c>RegExp(s, ALL)</c>.
    /// </summary>
    /// <param name="s">regexp string</param>
    /// <exception cref="ArgumentException">if an error occurred while parsing the regular expression</exception>
    public RegExp(string s) : this(s, All)
    {
    }

    /// <summary>
    /// Constructs new <c>RegExp</c> from a string.
    /// </summary>
    /// <param name="s">regexp string</param>
    /// <param name="syntax_flags">boolean 'or' of optional syntax constructs to be enabled</param>
    /// <exception cref="ArgumentException">if an error occurred while parsing the regular expression</exception>
    public RegExp(string s, int syntax_flags) : this(s, syntax_flags, 0)
    {
    }

    /// <summary>
    /// Constructs new <c>RegExp</c> from a string.
    /// </summary>
    /// <param name="s">regexp string</param>
    /// <param name="syntax_flags">boolean 'or' of optional syntax constructs to be enabled</param>
    /// <param name="match_flags">boolean 'or' of match behavior options such as case insensitivity</param>
    /// <exception cref="ArgumentException">if an error occurred while parsing the regular expression</exception>
    public RegExp(string s, int syntax_flags, int match_flags)
    {
        if (syntax_flags > All)
        {
            throw new ArgumentException("Illegal syntax flag");
        }

        if (match_flags > 0 && match_flags <= All)
        {
            throw new ArgumentException("Illegal match flag");
        }

        if ((match_flags & RemovedAsciiCaseInsensitive) != 0)
        {
            throw new ArgumentException("The ASCII_CASE_INSENSITIVE match flag (0x0100) has been removed, use CASE_INSENSITIVE");
        }

        flags = syntax_flags | match_flags;
        originalString = s;
        RegExp e;
        if (s.Length == 0)
            e = MakeString(flags, "");
        else
        {
            e = ParseUnionExp();
            if (pos < originalString.Length)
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

    internal RegExp(int flags, RegExpKind kind, RegExp exp1, RegExp exp2, string s, int c, int min, int max, int digits, int[] from, int[] to)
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
    internal static RegExp NewContainerNode(int flags, RegExpKind kind, RegExp exp1, RegExp exp2)
    {
        return new RegExp(flags, kind, exp1, exp2, null, 0, 0, 0, 0, null, null);
    }

    // Simplified construction of repeating nodes
    internal static RegExp NewRepeatingNode(int flags, RegExpKind kind, RegExp exp, int min, int max)
    {
        return new RegExp(flags, kind, exp, null, null, 0, min, max, 0, null, null);
    }

    // Simplified construction of leaf nodes
    internal static RegExp NewLeafNode(int flags, RegExpKind kind, string s, int c, int min, int max, int digits, int[] from, int[] to)
    {
        return new RegExp(flags, kind, null, null, s, c, min, max, digits, from, to);
    }

    /// <summary>
    /// Constructs new <c>Automaton</c> from this <c>RegExp</c>. Same as <c>toAutomaton(null)</c> (empty automaton map).
    /// </summary>
    public virtual Automaton ToAutomaton()
    {
        return ToAutomaton(null, null);
    }

    /// <summary>
    /// Constructs new <c>Automaton</c> from this <c>RegExp</c>.
    /// </summary>
    /// <param name="automaton_provider">provider of automata for named identifiers</param>
    /// <exception cref="ArgumentException">if this regular expression uses a named identifier that is
    ///     not available from the automaton provider</exception>
    public virtual Automaton ToAutomaton(AutomatonProvider automaton_provider)
    {
        return ToAutomaton(null, automaton_provider);
    }

    /// <summary>
    /// Constructs new <c>Automaton</c> from this <c>RegExp</c>.
    /// </summary>
    /// <param name="automata">a map from automaton identifiers to automata (of type <c>Automaton</c>).</param>
    /// <exception cref="ArgumentException">if this regular expression uses a named identifier that
    ///     does not occur in the automaton map</exception>
    public virtual Automaton ToAutomaton(Dictionary<string, Automaton> automata)
    {
        return ToAutomaton(automata, null);
    }

    private Automaton ToAutomaton(Dictionary<string, Automaton> automata, AutomatonProvider automaton_provider)
    {
        IList<Automaton> list;
        Automaton a = null;
        switch (kind)
        {
            case RegExpKind.RegexpUnion:
                list = new List<Automaton>();
                FindLeaves(exp1, RegExpKind.RegexpUnion, list, automata, automaton_provider);
                FindLeaves(exp2, RegExpKind.RegexpUnion, list, automata, automaton_provider);
                a = Operations.Union(list);
                break;
            case RegExpKind.RegexpConcatenation:
                list = new List<Automaton>();
                FindLeaves(exp1, RegExpKind.RegexpConcatenation, list, automata, automaton_provider);
                FindLeaves(exp2, RegExpKind.RegexpConcatenation, list, automata, automaton_provider);
                a = Operations.Concatenate(list);
                break;
            case RegExpKind.RegexpIntersection:
                a = Operations.Intersection(exp1.ToAutomaton(automata, automaton_provider), exp2.ToAutomaton(automata, automaton_provider));
                break;
            case RegExpKind.RegexpOptional:
                a = Operations.Optional(exp1.ToAutomaton(automata, automaton_provider));
                break;
            case RegExpKind.RegexpRepeat:
                a = Operations.Repeat(exp1.ToAutomaton(automata, automaton_provider));
                break;
            case RegExpKind.RegexpRepeatMin:
                a = exp1.ToAutomaton(automata, automaton_provider);
                a = Operations.Repeat(a, min);
                break;
            case RegExpKind.RegexpRepeatMinmax:
                a = exp1.ToAutomaton(automata, automaton_provider);
                a = Operations.Repeat(a, min, max);
                break;
            case RegExpKind.RegexpComplement:
                // we don't support arbitrary complement, just "negated character class"
                // this is just a list of characters (e.g. "a") or ranges (e.g. "b-d")
                a = exp1.ToAutomaton(automata, automaton_provider);
                a = Operations.Complement(a, int.MaxValue);
                break;
            case RegExpKind.RegexpChar:
                if (Check(CaseInsensitive))
                {
                    a = Automata.MakeCaseInsensitiveChar(c);
                }
                else
                {
                    a = Automata.MakeChar(c);
                }

                break;
            case RegExpKind.RegexpCharRange:
                a = Automata.MakeCharRange(from[0], to[0]);
                break;
            case RegExpKind.RegexpCharClass:
                a = Automata.MakeCharClass(from, to);
                break;
            case RegExpKind.RegexpAnychar:
                a = Automata.MakeAnyChar();
                break;
            case RegExpKind.RegexpEmpty:
                a = Automata.MakeEmpty();
                break;
            case RegExpKind.RegexpString:
                if (Check(CaseInsensitive))
                {
                    a = Automata.MakeCaseInsensitiveString(s);
                }
                else
                {
                    a = Automata.MakeString(s);
                }

                break;
            case RegExpKind.RegexpAnystring:
                a = Automata.MakeAnyString();
                break;
            case RegExpKind.RegexpAutomaton:
                Automaton? aa = null;
                if (automata != null)
                {
                    aa = automata.GetValueOrDefault(s);
                }

                if (aa == null && automaton_provider != null)
                {
                    try
                    {
                        aa = automaton_provider(s);
                    }
                    catch (IOException e)
                    {
                        throw new ArgumentException(nameof(IOException), e);
                    }
                }

                if (aa == null)
                {
                    throw new ArgumentException("'" + s + "' not found");
                }

                a = aa;
                break;
            case RegExpKind.RegexpInterval:
                a = Automata.MakeDecimalInterval(min, max, digits);
                break;
        }

        return a;
    }

    /// <summary>
    /// <para>
    /// This function handles uses the Unicode spec for generating case-insensitive alternates.
    /// </para>
    /// <para>
    /// See the <see cref="CaseInsensitive"/> flag for details on case folding within the Unicode spec.
    /// </para>
    /// </summary>
    /// <param name="codepoint">the Character code point to encode as an Automaton</param>
    /// <returns>the original codepoint and the set of alternates</returns>
    private int[] ToCaseInsensitiveChar(int codepoint)
    {
        IntArrayList list = new IntArrayList();
        CaseExpansion.Expand(codepoint, (int variant) =>
        {
            list.Add(variant);
        });
        list.Sort();
        return list.ToArray();
    }

    /// <summary>
    /// <para>
    /// Expands range to include case-insensitive matches.
    /// </para>
    /// <para>
    /// This is expensive: case-insensitive range involves iterating over the range space, adding
    /// alternatives. Jump on the grenade here, contain CPU and memory explosion just to this method
    /// activated by optional flag.
    /// </para>
    /// </summary>
    private void ExpandCaseInsensitiveRange(int start, int end, IntArrayList rangeStarts, IntArrayList rangeEnds)
    {
        if (start > end)
            throw new ArgumentException("invalid range: from (" + start + ") cannot be > to (" + end + ")");
        // contain the explosion of transitions by using a throwaway state
        Automaton scratch = new Automaton();
        int state = scratch.CreateState();
        // iterate over range, adding codepoint and any alternatives as transitions
        for (int i = start; i <= end; i++)
        {
            CaseExpansion.Expand(i, (int ch) =>
            {
                scratch.AddTransition(state, state, ch);
            });
        }

        // compress transitions
        scratch.FinishState();
        // add compressed ranges to list
        Transition transition = new Transition();
        int numTransitions = scratch.InitTransition(state, transition);
        for (int i = 0; i < numTransitions; i++)
        {
            scratch.GetNextTransition(transition);
            rangeStarts.Add(transition.min);
            rangeEnds.Add(transition.max);
        }
    }

    private void FindLeaves(RegExp exp, RegExpKind kind, IList<Automaton> list, Dictionary<string, Automaton> automata, AutomatonProvider automaton_provider)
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

    internal virtual StringBuilder EscapeCharIfNeeded(StringBuilder b, int codePoint)
    {
        // From https://docs.oracle.com/javase/8/docs/api/java/util/regex/Pattern.html#bs
        // "It is an error to use a backslash prior to any alphabetic character that does not denote
        // an escaped
        // construct;"
        // Plus, ASCII characters conflict with character classes.
        // Escape only characters which are NOT in [A-Za-z]
        if (!((codePoint >= 65 && codePoint <= 90) || (codePoint >= 97 && codePoint <= 122)))
        {
            b.Append("\\");
        }

        return b.AppendCodePoint(codePoint);
    }

    internal virtual void ToStringBuilder(StringBuilder b)
    {
        switch (kind)
        {
            case RegExpKind.RegexpUnion:
                b.Append("(");
                exp1.ToStringBuilder(b);
                b.Append("|");
                exp2.ToStringBuilder(b);
                b.Append(")");
                break;
            case RegExpKind.RegexpConcatenation:
                exp1.ToStringBuilder(b);
                exp2.ToStringBuilder(b);
                break;
            case RegExpKind.RegexpIntersection:
                b.Append("(");
                exp1.ToStringBuilder(b);
                b.Append("&");
                exp2.ToStringBuilder(b);
                b.Append(")");
                break;
            case RegExpKind.RegexpOptional:
                b.Append("(");
                exp1.ToStringBuilder(b);
                b.Append(")?");
                break;
            case RegExpKind.RegexpRepeat:
                b.Append("(");
                exp1.ToStringBuilder(b);
                b.Append(")*");
                break;
            case RegExpKind.RegexpRepeatMin:
                b.Append("(");
                exp1.ToStringBuilder(b);
                b.Append("){").Append(min).Append(",}");
                break;
            case RegExpKind.RegexpRepeatMinmax:
                b.Append("(");
                exp1.ToStringBuilder(b);
                b.Append("){").Append(min).Append(",").Append(max).Append("}");
                break;
            case RegExpKind.RegexpComplement:
                b.Append("~(");
                exp1.ToStringBuilder(b);
                b.Append(")");
                break;
            case RegExpKind.RegexpChar:
                EscapeCharIfNeeded(b, c);
                break;
            case RegExpKind.RegexpCharRange:
                b.Append("[");
                EscapeCharIfNeeded(b, from[0]);
                b.Append("-");
                EscapeCharIfNeeded(b, to[0]);
                b.Append("]");
                break;
            case RegExpKind.RegexpCharClass:
                b.Append("[");
                for (int i = 0; i < from.Length; i++)
                {
                    if (from[i] == to[i])
                    {
                        b.Append("\\").AppendCodePoint(from[i]);
                    }
                    else
                    {
                        b.Append("\\").AppendCodePoint(from[i]);
                        b.Append("-\\").AppendCodePoint(to[i]);
                    }
                }

                b.Append("]");
                break;
            case RegExpKind.RegexpAnychar:
                b.Append(".");
                break;
            case RegExpKind.RegexpEmpty:
                b.Append("#");
                break;
            case RegExpKind.RegexpString:
                b.Append("\"").Append(s).Append("\"");
                break;
            case RegExpKind.RegexpAnystring:
                b.Append("@");
                break;
            case RegExpKind.RegexpAutomaton:
                b.Append("<").Append(s).Append(">");
                break;
            case RegExpKind.RegexpInterval:
                string s1 = Convert.ToString(min, CultureInfo.InvariantCulture);
                string s2 = Convert.ToString(max, CultureInfo.InvariantCulture);
                b.Append("<");
                if (digits > 0)
                    for (int i = s1.Length; i < digits; i++)
                        b.Append('0');
                b.Append(s1).Append("-");
                if (digits > 0)
                    for (int i = s2.Length; i < digits; i++)
                        b.Append('0');
                b.Append(s2).Append(">");
                break;
        }
    }

    /// <summary>
    /// Like to string, but more verbose (shows the hierarchy more clearly).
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
            case RegExpKind.RegexpUnion:
            case RegExpKind.RegexpConcatenation:
            case RegExpKind.RegexpIntersection:
                b.Append(indent);
                b.Append(kind.Name());
                b.Append('\n');
                exp1.ToStringTree(b, indent + "  ");
                exp2.ToStringTree(b, indent + "  ");
                break;
            case RegExpKind.RegexpOptional:
            case RegExpKind.RegexpRepeat:
            case RegExpKind.RegexpComplement:
                b.Append(indent);
                b.Append(kind.Name());
                b.Append('\n');
                exp1.ToStringTree(b, indent + "  ");
                break;
            case RegExpKind.RegexpRepeatMin:
                b.Append(indent);
                b.Append(kind.Name());
                b.Append(" min=");
                b.Append(min);
                b.Append('\n');
                exp1.ToStringTree(b, indent + "  ");
                break;
            case RegExpKind.RegexpRepeatMinmax:
                b.Append(indent);
                b.Append(kind.Name());
                b.Append(" min=");
                b.Append(min);
                b.Append(" max=");
                b.Append(max);
                b.Append('\n');
                exp1.ToStringTree(b, indent + "  ");
                break;
            case RegExpKind.RegexpChar:
                b.Append(indent);
                b.Append(kind.Name());
                b.Append(" char=");
                b.AppendCodePoint(c);
                b.Append('\n');
                break;
            case RegExpKind.RegexpCharRange:
                b.Append(indent);
                b.Append(kind.Name());
                b.Append(" from=");
                b.AppendCodePoint(from[0]);
                b.Append(" to=");
                b.AppendCodePoint(to[0]);
                b.Append('\n');
                break;
            case RegExpKind.RegexpCharClass:
                b.Append(indent);
                b.Append(kind.Name());
                b.Append(" starts=");
                b.Append(ToHexString(from));
                b.Append(" ends=");
                b.Append(ToHexString(to));
                b.Append('\n');
                break;
            case RegExpKind.RegexpAnychar:
            case RegExpKind.RegexpEmpty:
                b.Append(indent);
                b.Append(kind.Name());
                b.Append('\n');
                break;
            case RegExpKind.RegexpString:
                b.Append(indent);
                b.Append(kind.Name());
                b.Append(" string=");
                b.Append(s);
                b.Append('\n');
                break;
            case RegExpKind.RegexpAnystring:
                b.Append(indent);
                b.Append(kind.Name());
                b.Append('\n');
                break;
            case RegExpKind.RegexpAutomaton:
                b.Append(indent);
                b.Append(kind.Name());
                b.Append('\n');
                break;
            case RegExpKind.RegexpInterval:
                b.Append(indent);
                b.Append(kind.Name());
                string s1 = Convert.ToString(min, CultureInfo.InvariantCulture);
                string s2 = Convert.ToString(max, CultureInfo.InvariantCulture);
                b.Append("<");
                if (digits > 0)
                    for (int i = s1.Length; i < digits; i++)
                        b.Append('0');
                b.Append(s1).Append("-");
                if (digits > 0)
                    for (int i = s2.Length; i < digits; i++)
                        b.Append('0');
                b.Append(s2).Append(">");
                b.Append('\n');
                break;
        }
    }

    /// <summary>
    /// prints like <c>[U+002A U+FD72 U+1FFFF]</c>
    /// </summary>
    private StringBuilder ToHexString(int[] range)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        foreach (int codepoint in range)
        {
            if (sb.Length > 1)
            {
                sb.Append(' ');
            }

            sb.Append(String.Format(Locale.Root, "U+{0:X4}", codepoint));
        }

        sb.Append(']');
        return sb;
    }

    /// <summary>
    /// Returns set of automaton identifiers that occur in this regular expression.
    /// </summary>
    public virtual HashSet<string> GetIdentifiers()
    {
        HashSet<string> set = new HashSet<string>();
        GetIdentifiers(set);
        return set;
    }

    internal virtual void GetIdentifiers(HashSet<string> set)
    {
        switch (kind)
        {
            case RegExpKind.RegexpUnion:
            case RegExpKind.RegexpConcatenation:
            case RegExpKind.RegexpIntersection:
                exp1.GetIdentifiers(set);
                exp2.GetIdentifiers(set);
                break;
            case RegExpKind.RegexpOptional:
            case RegExpKind.RegexpRepeat:
            case RegExpKind.RegexpRepeatMin:
            case RegExpKind.RegexpRepeatMinmax:
            case RegExpKind.RegexpComplement:
                exp1.GetIdentifiers(set);
                break;
            case RegExpKind.RegexpAutomaton:
                set.Add(s);
                break;
            case RegExpKind.RegexpAnychar:
            case RegExpKind.RegexpAnystring:
            case RegExpKind.RegexpChar:
            case RegExpKind.RegexpCharRange:
            case RegExpKind.RegexpCharClass:
            case RegExpKind.RegexpEmpty:
            case RegExpKind.RegexpInterval:
            case RegExpKind.RegexpString:
            default:
                break;
        }
    }

    internal static RegExp MakeUnion(int flags, RegExp exp1, RegExp exp2)
    {
        return NewContainerNode(flags, RegExpKind.RegexpUnion, exp1, exp2);
    }

    internal static RegExp MakeConcatenation(int flags, RegExp exp1, RegExp exp2)
    {
        if ((exp1.kind == RegExpKind.RegexpChar || exp1.kind == RegExpKind.RegexpString) && (exp2.kind == RegExpKind.RegexpChar || exp2.kind == RegExpKind.RegexpString))
            return MakeString(flags, exp1, exp2);
        RegExp rexp1, rexp2;
        if (exp1.kind == RegExpKind.RegexpConcatenation && (exp1.exp2.kind == RegExpKind.RegexpChar || exp1.exp2.kind == RegExpKind.RegexpString) && (exp2.kind == RegExpKind.RegexpChar || exp2.kind == RegExpKind.RegexpString))
        {
            rexp1 = exp1.exp1;
            rexp2 = MakeString(flags, exp1.exp2, exp2);
        }
        else if ((exp1.kind == RegExpKind.RegexpChar || exp1.kind == RegExpKind.RegexpString) && exp2.kind == RegExpKind.RegexpConcatenation && (exp2.exp1.kind == RegExpKind.RegexpChar || exp2.exp1.kind == RegExpKind.RegexpString))
        {
            rexp1 = MakeString(flags, exp1, exp2.exp1);
            rexp2 = exp2.exp2;
        }
        else
        {
            rexp1 = exp1;
            rexp2 = exp2;
        }

        return NewContainerNode(flags, RegExpKind.RegexpConcatenation, rexp1, rexp2);
    }

    private static RegExp MakeString(int flags, RegExp exp1, RegExp exp2)
    {
        StringBuilder b = new StringBuilder();
        if (exp1.kind == RegExpKind.RegexpString)
            b.Append(exp1.s);
        else
            b.AppendCodePoint(exp1.c);
        if (exp2.kind == RegExpKind.RegexpString)
            b.Append(exp2.s);
        else
            b.AppendCodePoint(exp2.c);
        return MakeString(flags, b.ToString());
    }

    internal static RegExp MakeIntersection(int flags, RegExp exp1, RegExp exp2)
    {
        return NewContainerNode(flags, RegExpKind.RegexpIntersection, exp1, exp2);
    }

    internal static RegExp MakeOptional(int flags, RegExp exp)
    {
        return NewContainerNode(flags, RegExpKind.RegexpOptional, exp, null);
    }

    internal static RegExp MakeRepeat(int flags, RegExp exp)
    {
        return NewContainerNode(flags, RegExpKind.RegexpRepeat, exp, null);
    }

    internal static RegExp MakeRepeat(int flags, RegExp exp, int min)
    {
        return NewRepeatingNode(flags, RegExpKind.RegexpRepeatMin, exp, min, 0);
    }

    internal static RegExp MakeRepeat(int flags, RegExp exp, int min, int max)
    {
        return NewRepeatingNode(flags, RegExpKind.RegexpRepeatMinmax, exp, min, max);
    }

    internal static RegExp MakeComplement(int flags, RegExp exp)
    {
        return NewContainerNode(flags, RegExpKind.RegexpComplement, exp, null);
    }

    internal static RegExp MakeChar(int flags, int c)
    {
        return NewLeafNode(flags, RegExpKind.RegexpChar, null, c, 0, 0, 0, null, null);
    }

    internal static RegExp MakeCharRange(int flags, int from, int to)
    {
        if (from > to)
            throw new ArgumentException("invalid range: from (" + from + ") cannot be > to (" + to + ")");
        return NewLeafNode(flags, RegExpKind.RegexpCharRange, null, 0, 0, 0, 0, new int[] { from }, new int[] { to });
    }

    internal static RegExp MakeCharClass(int flags, int[] from, int[] to)
    {
        if (from.Length != to.Length)
        {
            throw new InvalidOperationException(String.Format(Locale.Root, "invalid class: from.length ({0}) != to.length ({1})", from.Length, to.Length));
        }

        for (int i = 0; i < from.Length; i++)
        {
            if (from[i] > to[i])
            {
                throw new ArgumentException("invalid range: from (" + from[i] + ") cannot be > to (" + to[i] + ")");
            }
        }

        return NewLeafNode(flags, RegExpKind.RegexpCharClass, null, 0, 0, 0, 0, from, to);
    }

    internal static RegExp MakeAnyChar(int flags)
    {
        return NewContainerNode(flags, RegExpKind.RegexpAnychar, null, null);
    }

    internal static RegExp MakeEmpty(int flags)
    {
        return NewContainerNode(flags, RegExpKind.RegexpEmpty, null, null);
    }

    internal static RegExp MakeString(int flags, string s)
    {
        return NewLeafNode(flags, RegExpKind.RegexpString, s, 0, 0, 0, 0, null, null);
    }

    internal static RegExp MakeAnyString(int flags)
    {
        return NewContainerNode(flags, RegExpKind.RegexpAnystring, null, null);
    }

    internal static RegExp MakeAutomaton(int flags, string s)
    {
        return NewLeafNode(flags, RegExpKind.RegexpAutomaton, s, 0, 0, 0, 0, null, null);
    }

    internal static RegExp MakeInterval(int flags, int min, int max, int digits)
    {
        return NewLeafNode(flags, RegExpKind.RegexpInterval, null, 0, min, max, digits, null, null);
    }

    private bool Peek(string s)
    {
        return More() && s.IndexOf(originalString.CodePointAt(pos)) != -1;
    }

    private bool Match(int c)
    {
        if (pos >= originalString.Length)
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
        return pos < originalString.Length;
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
        return IterativeParseExp(this.ParseInterExp, () => Match('|'), RegExp.MakeUnion);
    }

    internal RegExp ParseInterExp()
    {
        return IterativeParseExp(this.ParseConcatExp, () => Check(Intersection) && Match('&'), RegExp.MakeIntersection);
    }

    internal RegExp ParseConcatExp()
    {
        return IterativeParseExp(this.ParseRepeatExp, () => More() && !Peek(")|") && (!Check(Intersection) || !Peek("&")), RegExp.MakeConcatenation);
    }

    /// <summary>
    /// Custom Functional Interface for a Supplying methods with signature of RegExp(int int1, RegExp
    /// exp1, RegExp exp2)
    /// </summary>
    private delegate RegExp MakeRegexGroup(int int1, RegExp exp1, RegExp exp2);

    private RegExp IterativeParseExp(Func<RegExp> gather, Func<bool> stop, MakeRegexGroup associativeReduce)
    {
        RegExp result = gather.Get();
        while (stop() == true)
        {
            RegExp e = gather.Get();
            result = associativeReduce(flags, result, e);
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
                int n = ParseRepeatCount(start);
                int m = -1;
                if (Match(','))
                {
                    start = pos;
                    while (Peek("0123456789"))
                        Next();
                    if (start != pos)
                        m = ParseRepeatCount(start);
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

    // Java's NumberFormatException is an IllegalArgumentException, the exceptions of int.Parse are no ArgumentException
    private int ParseRepeatCount(int start)
    {
        string count = originalString.SubstringFromTo(start, pos);
        if (!int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out int n))
            throw new ArgumentException("For input string: \"" + count + "\"");
        return n;
    }

    internal RegExp ParseComplExp()
    {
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
        IntArrayList starts = new IntArrayList();
        IntArrayList ends = new IntArrayList();
        do
        {
            // look for escape
            if (Match('\\'))
            {
                if (Peek("\\ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz"))
                {
                    // special "escape" or invalid escape
                    ExpandPreDefined(starts, ends);
                }
                else
                {
                    // escaped character, don't parse it
                    int c = Next();
                    starts.Add(c);
                    ends.Add(c);
                }
            }
            else
            {
                // parse a character
                int c = ParseCharExp();
                if (Match('-'))
                {
                    if (Check(CaseInsensitiveRange))
                    {
                        ExpandCaseInsensitiveRange(c, ParseCharExp(), starts, ends);
                    }
                    else
                    {
                        // simple range from c-d
                        starts.Add(c);
                        ends.Add(ParseCharExp());
                    }
                }
                else if (Check(CaseInsensitive))
                {
                    // single case-insensitive character
                    foreach (int form in ToCaseInsensitiveChar(c))
                    {
                        starts.Add(form);
                        ends.Add(form);
                    }
                }
                else
                {
                    // single character
                    starts.Add(c);
                    ends.Add(c);
                }
            }
        }
        while (More() && !Peek("]"));
        // not sure why we bother optimizing nodes, same automaton...
        // definitely saves time vs fixing toString()-based tests.
        if (starts.Count() == 1)
        {
            if (starts[0] == ends[0])
            {
                return MakeChar(flags, starts[0]);
            }
            else
            {
                return MakeCharRange(flags, starts[0], ends[0]);
            }
        }
        else
        {
            return MakeCharClass(flags, starts.ToArray(), ends.ToArray());
        }
    }

    internal virtual void ExpandPreDefined(IntArrayList starts, IntArrayList ends)
    {
        if (Peek("\\"))
        {
            // escape
            starts.Add((int)'\\');
            ends.Add((int)'\\');
            Next();
        }
        else if (Peek("d"))
        {
            // digit: [0-9]
            starts.Add((int)'0');
            ends.Add((int)'9');
            Next();
        }
        else if (Peek("D"))
        {
            // non-digit: [^0-9]
            starts.Add(Character.MinCodePoint);
            ends.Add('0' - 1);
            starts.Add('9' + 1);
            ends.Add(Character.MaxCodePoint);
            Next();
        }
        else if (Peek("s"))
        {
            // whitespace: [\t-\n\r ]
            starts.Add((int)'\t');
            ends.Add((int)'\n');
            starts.Add((int)'\r');
            ends.Add((int)'\r');
            starts.Add((int)' ');
            ends.Add((int)' ');
            Next();
        }
        else if (Peek("S"))
        {
            // non-whitespace: [^\t-\n\r ]
            starts.Add(Character.MinCodePoint);
            ends.Add('\t' - 1);
            starts.Add('\n' + 1);
            ends.Add('\r' - 1);
            starts.Add('\r' + 1);
            ends.Add(' ' - 1);
            starts.Add(' ' + 1);
            ends.Add(Character.MaxCodePoint);
            Next();
        }
        else if (Peek("w"))
        {
            // word: [0-9A-Z_a-z]
            starts.Add((int)'0');
            ends.Add((int)'9');
            starts.Add((int)'A');
            ends.Add((int)'Z');
            starts.Add((int)'_');
            ends.Add((int)'_');
            starts.Add((int)'a');
            ends.Add((int)'z');
            Next();
        }
        else if (Peek("W"))
        {
            // non-word: [^0-9A-Z_a-z]
            starts.Add(Character.MinCodePoint);
            ends.Add('0' - 1);
            starts.Add('9' + 1);
            ends.Add('A' - 1);
            starts.Add('Z' + 1);
            ends.Add('_' - 1);
            starts.Add('_' + 1);
            ends.Add('a' - 1);
            starts.Add('z' + 1);
            ends.Add(Character.MaxCodePoint);
            Next();
        }
        else if (Peek("abcefghijklmnopqrtuvxyz") || Peek("ABCEFGHIJKLMNOPQRTUVXYZ"))
        {
            // From https://docs.oracle.com/javase/8/docs/api/java/util/regex/Pattern.html#bs
            // "It is an error to use a backslash prior to any alphabetic character that does not denote
            // an escaped
            // construct;"
            throw new ArgumentException("invalid character class \\" + Next());
        }
    }

    internal RegExp MatchPredefinedCharacterClass()
    {
        // See https://docs.oracle.com/javase/tutorial/essential/regex/pre_char_classes.html
        if (Match('\\') && Peek("\\ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz"))
        {
            var starts = new IntArrayList();
            var ends = new IntArrayList();
            ExpandPreDefined(starts, ends);
            return MakeCharClass(flags, starts.ToArray(), ends.ToArray());
        }

        return null;
    }

    internal RegExp ParseSimpleExp()
    {
        if (Match('.'))
            return MakeAnyChar(flags);
        else if (Check(Empty) && Match('#'))
            return MakeEmpty(flags);
        else if (Check(Anystring) && Match('@'))
            return MakeAnyString(flags);
        else if (Match('"'))
        {
            int start = pos;
            while (More() && !Peek("\""))
                Next();
            if (!Match('"'))
                throw new ArgumentException("expected '\"' at position " + pos);
            return MakeString(flags, originalString.SubstringFromTo(start, pos - 1));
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
        else if ((Check(Automaton) || Check(Interval)) && Match('<'))
        {
            int start = pos;
            while (More() && !Peek(">"))
                Next();
            if (!Match('>'))
                throw new ArgumentException("expected '>' at position " + pos);
            string s = originalString.SubstringFromTo(start, pos - 1);
            int i = s.IndexOf('-');
            if (i == -1)
            {
                if (!Check(Automaton))
                    throw new ArgumentException("interval syntax error at position " + (pos - 1));
                return MakeAutomaton(flags, s);
            }
            else
            {
                if (!Check(Interval))
                    throw new ArgumentException("illegal identifier at position " + (pos - 1));
                try
                {
                    if (i == 0 || i == s.Length - 1 || i != s.LastIndexOf('-'))
                        throw new NumberFormatException();
                    string smin = s.SubstringFromTo(0, i);
                    string smax = s.Substring(i + 1);
                    int imin = int.Parse(smin, CultureInfo.InvariantCulture);
                    int imax = int.Parse(smax, CultureInfo.InvariantCulture);
                    int digits;
                    if (smin.Length == smax.Length)
                        digits = smin.Length;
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
                catch (Exception e) when (e is FormatException or OverflowException)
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

/// <summary>
/// The type of expression represented by a RegExp node.
/// </summary>
public enum RegExpKind
{
    /// <summary>
    /// The union of two expressions
    /// </summary>
    RegexpUnion,
    /// <summary>
    /// A sequence of two expressions
    /// </summary>
    RegexpConcatenation,
    /// <summary>
    /// The intersection of two expressions
    /// </summary>
    RegexpIntersection,
    /// <summary>
    /// An optional expression
    /// </summary>
    RegexpOptional,
    /// <summary>
    /// An expression that repeats
    /// </summary>
    RegexpRepeat,
    /// <summary>
    /// An expression that repeats a minimum number of times
    /// </summary>
    RegexpRepeatMin,
    /// <summary>
    /// An expression that repeats a minimum and maximum number of times
    /// </summary>
    RegexpRepeatMinmax,
    /// <summary>
    /// The complement of a character class
    /// </summary>
    RegexpComplement,
    /// <summary>
    /// A Character
    /// </summary>
    RegexpChar,
    /// <summary>
    /// A Character range
    /// </summary>
    RegexpCharRange,
    /// <summary>
    /// A Character class (list of ranges)
    /// </summary>
    RegexpCharClass,
    /// <summary>
    /// Any Character allowed
    /// </summary>
    RegexpAnychar,
    /// <summary>
    /// An empty expression
    /// </summary>
    RegexpEmpty,
    /// <summary>
    /// A string expression
    /// </summary>
    RegexpString,
    /// <summary>
    /// Any string allowed
    /// </summary>
    RegexpAnystring,
    /// <summary>
    /// An Automaton expression
    /// </summary>
    RegexpAutomaton,
    /// <summary>
    /// An Interval expression
    /// </summary>
    RegexpInterval
}
