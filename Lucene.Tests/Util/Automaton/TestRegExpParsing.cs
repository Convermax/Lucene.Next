using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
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

namespace Lucene.Util.Automaton;
public class TestRegExpParsing : LuceneTestCase
{
    public virtual void TestAnyChar()
    {
        RegExp re = new RegExp(".");
        AssertEquals(".", re.ToString());
        AssertEquals("REGEXP_ANYCHAR\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeAnyChar();
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestAnyString()
    {
        RegExp re = new RegExp("@", RegExp.ANYSTRING);
        AssertEquals("@", re.ToString());
        AssertEquals("REGEXP_ANYSTRING\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeAnyString();
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestChar()
    {
        RegExp re = new RegExp("c");
        AssertEquals("c", re.ToString());
        AssertEquals("REGEXP_CHAR char=c\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('c');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCaseInsensitiveChar()
    {
        RegExp re = new RegExp("c", RegExp.NONE, RegExp.ASCII_CASE_INSENSITIVE);
        AssertEquals("c", re.ToString());
        AssertEquals("REGEXP_CHAR char=c\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeCharSet(new int[] { 'c', 'C' });
        AssertSameLanguage(expected, actual);
    }

    // individual characters (only) inside a class are treated as case insensitive.
    public virtual void TestCaseInsensitiveClassChar()
    {
        RegExp re = new RegExp("[c]", RegExp.NONE, RegExp.ASCII_CASE_INSENSITIVE);
        AssertEquals("REGEXP_CHAR_CLASS starts=[U+0043 U+0063] ends=[U+0043 U+0063]\n", re.ToStringTree());
        AutomatonTestUtil.AssertMinimalDFA(re.ToAutomaton());
    }

    // ranges aren't treated as case-insensitive, unless special flag is provided
    public virtual void TestCaseInsensitiveClassRangeDisabled()
    {
        RegExp re = new RegExp("[c-d]", RegExp.NONE, RegExp.ASCII_CASE_INSENSITIVE);
        AssertEquals("REGEXP_CHAR_RANGE from=c to=d\n", re.ToStringTree());
        AutomatonTestUtil.AssertMinimalDFA(re.ToAutomaton());
    }

    // case insensitive range
    public virtual void TestCaseInsensitiveClassRange()
    {
        RegExp re = new RegExp("[c-d]", RegExp.NONE, RegExp.CASE_INSENSITIVE_RANGE);
        AssertEquals("REGEXP_CHAR_CLASS starts=[U+0043 U+0063] ends=[U+0044 U+0064]\n", re.ToStringTree());
        AutomatonTestUtil.AssertMinimalDFA(re.ToAutomaton());
    }

    // common enough that we need to ensure this one is efficient
    public virtual void TestCaseInsensitiveClassRangeCompression()
    {
        RegExp re = new RegExp("[a-z]", RegExp.NONE, RegExp.CASE_INSENSITIVE_RANGE);
        AssertEquals("REGEXP_CHAR_CLASS starts=[U+0041 U+0061 U+017F U+212A] ends=[U+005A U+007A U+017F U+212A]\n", re.ToStringTree());
        AutomatonTestUtil.AssertMinimalDFA(re.ToAutomaton());
    }

    public virtual void TestCaseInsensitiveCharUpper()
    {
        RegExp re = new RegExp("C", RegExp.NONE, RegExp.ASCII_CASE_INSENSITIVE);
        AssertEquals("C", re.ToString());
        AssertEquals("REGEXP_CHAR char=C\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeCharSet(new int[] { 'c', 'C' });
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCaseInsensitiveCharNotSensitive()
    {
        RegExp re = new RegExp("4", RegExp.NONE, RegExp.ASCII_CASE_INSENSITIVE);
        AssertEquals("\\4", re.ToString());
        AssertEquals("REGEXP_CHAR char=4\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('4');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCaseInsensitiveCharNonAscii()
    {
        RegExp re = new RegExp("Ж", RegExp.NONE, RegExp.ASCII_CASE_INSENSITIVE);
        AssertEquals("\\Ж", re.ToString());
        AssertEquals("REGEXP_CHAR char=Ж\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeCharSet(new int[] { 'Ж', 'ж' });
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCaseInsensitiveCharUnicode()
    {
        RegExp re = new RegExp("Ж", RegExp.NONE, RegExp.CASE_INSENSITIVE);
        AssertEquals("\\Ж", re.ToString());
        AssertEquals("REGEXP_CHAR char=Ж\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeCharSet(new int[] { 'Ж', 'ж' });
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCaseInsensitiveCharUnicodeSigma()
    {
        RegExp re = new RegExp("σ", RegExp.NONE, RegExp.CASE_INSENSITIVE);
        AssertEquals("\\σ", re.ToString());
        AssertEquals("REGEXP_CHAR char=σ\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeCharSet(new int[] { 'Σ', 'σ', 'ς' });
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestNegatedChar()
    {
        RegExp re = new RegExp("[^c]");
        // TODO: would be nice to emit negated class rather than this
        AssertEquals("(.&~(c))", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_INTERSECTION", "  REGEXP_ANYCHAR", "  REGEXP_COMPLEMENT", "    REGEXP_CHAR char=c\n"), re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Union(ListUtils.Of(Automata.MakeCharRange(0, 'b'), Automata.MakeCharRange('d', int.MaxValue)));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestNegatedClass()
    {
        RegExp re = new RegExp("[^c-da]");
        AssertEquals(String.Join("\n", "REGEXP_INTERSECTION", "  REGEXP_ANYCHAR", "  REGEXP_COMPLEMENT", "    REGEXP_CHAR_CLASS starts=[U+0063 U+0061] ends=[U+0064 U+0061]\n"), re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
    }

    public virtual void TestCharRange()
    {
        RegExp re = new RegExp("[b-d]");
        AssertEquals("[b-d]", re.ToString());
        AssertEquals("REGEXP_CHAR_RANGE from=b to=d\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeCharRange('b', 'd');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestNegatedCharRange()
    {
        RegExp re = new RegExp("[^b-d]");
        // TODO: would be nice to emit negated class rather than this
        AssertEquals("(.&~([b-d]))", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_INTERSECTION", "  REGEXP_ANYCHAR", "  REGEXP_COMPLEMENT", "    REGEXP_CHAR_RANGE from=b to=d\n"), re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Union(ListUtils.Of(Automata.MakeCharRange(0, 'a'), Automata.MakeCharRange('e', int.MaxValue)));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestIllegalCharRange()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("[z-a]");
        }));
    }

    public virtual void TestCharClassDigit()
    {
        RegExp re = new RegExp("[\\d]");
        AssertEquals("[\\0-\\9]", re.ToString());
        AssertEquals("REGEXP_CHAR_RANGE from=0 to=9\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeCharRange('0', '9');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCharClassNonDigit()
    {
        RegExp re = new RegExp("[\\D]");
        AssertEquals("REGEXP_CHAR_CLASS starts=[U+0000 U+003A] ends=[U+002F U+10FFFF]\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = AutomatonTestUtil.Minus(Automata.MakeAnyChar(), Automata.MakeCharRange('0', '9'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCharClassWhitespace()
    {
        RegExp re = new RegExp("[\\s]");
        AssertEquals("REGEXP_CHAR_CLASS starts=[U+0009 U+000D U+0020] ends=[U+000A U+000D U+0020]\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Union(ListUtils.Of(Automata.MakeChar(' '), Automata.MakeChar('\n'), Automata.MakeChar('\r'), Automata.MakeChar('\t')));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCharClassNonWhitespace()
    {
        RegExp re = new RegExp("[\\S]");
        AssertEquals("REGEXP_CHAR_CLASS starts=[U+0000 U+000B U+000E U+0021] ends=[U+0008 U+000C U+001F U+10FFFF]\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeAnyChar();
        expected = AutomatonTestUtil.Minus(expected, Automata.MakeChar(' '), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        expected = AutomatonTestUtil.Minus(expected, Automata.MakeChar('\n'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        expected = AutomatonTestUtil.Minus(expected, Automata.MakeChar('\r'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        expected = AutomatonTestUtil.Minus(expected, Automata.MakeChar('\t'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCharClassWord()
    {
        RegExp re = new RegExp("[\\w]");
        AssertEquals("[\\0-\\9\\A-\\Z\\_\\a-\\z]", re.ToString());
        AssertEquals("REGEXP_CHAR_CLASS starts=[U+0030 U+0041 U+005F U+0061] ends=[U+0039 U+005A U+005F U+007A]\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Union(ListUtils.Of(Automata.MakeCharRange('a', 'z'), Automata.MakeCharRange('A', 'Z'), Automata.MakeCharRange('0', '9'), Automata.MakeChar('_')));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCharClassNonWord()
    {
        RegExp re = new RegExp("[\\W]");
        AssertEquals("REGEXP_CHAR_CLASS starts=[U+0000 U+003A U+005B U+0060 U+007B] ends=[U+002F U+0040 U+005E U+0060 U+10FFFF]\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeAnyChar();
        expected = AutomatonTestUtil.Minus(expected, Automata.MakeCharRange('a', 'z'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        expected = AutomatonTestUtil.Minus(expected, Automata.MakeCharRange('A', 'Z'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        expected = AutomatonTestUtil.Minus(expected, Automata.MakeCharRange('0', '9'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        expected = AutomatonTestUtil.Minus(expected, Automata.MakeChar('_'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertSameLanguage(expected, actual);
    }

    // char class with a couple of ranges, predefined,and individual chars
    public virtual void TestJumboCharClass()
    {
        RegExp re = new RegExp("[0-5a\\sbc-d]");
        AssertEquals("REGEXP_CHAR_CLASS starts=[U+0030 U+0061 U+0009 U+000D U+0020 U+0062 U+0063] ends=[U+0035 U+0061 U+000A U+000D U+0020 U+0062 U+0064]\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
    }

    public virtual void TestTruncatedCharClass()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("[b-d");
        }));
    }

    public virtual void TestBogusCharClass()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("[\\q]");
        }));
    }

    public virtual void TestEscapedNotCharClass()
    {
        RegExp re = new RegExp("[\\?]");
        AssertEquals("\\?", re.ToString());
        AssertEquals("REGEXP_CHAR char=?\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('?');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestEscapedSlashNotCharClass()
    {
        RegExp re = new RegExp("[\\\\]");
        AssertEquals("\\\\", re.ToString());
        AssertEquals("REGEXP_CHAR char=\\\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('\\');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestEscapedDashCharClass()
    {
        RegExp re = new RegExp("[\\-]");
        AssertEquals("REGEXP_CHAR char=-\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('-');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestEmpty()
    {
        RegExp re = new RegExp("#", RegExp.EMPTY);
        AssertEquals("#", re.ToString());
        AssertEquals("REGEXP_EMPTY\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeEmpty();
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestEmptyClass()
    {
        Exception expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("[]");
        }));
        AssertEquals("expected ']' at position 2", expected.GetMessage());
    }

    public virtual void TestEscapedInvalidClass()
    {
        Exception expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("[\\]");
        }));
        AssertEquals("expected ']' at position 3", expected.GetMessage());
    }

    public virtual void TestInterval()
    {
        RegExp re = new RegExp("<5-40>");
        AssertEquals("<5-40>", re.ToString());
        AssertEquals("REGEXP_INTERVAL<5-40>\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        // TODO: numeric intervals are NFAs
        AutomatonTestUtil.AssertCleanNFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeDecimalInterval(5, 40, 0);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestBackwardsInterval()
    {
        RegExp re = new RegExp("<40-5>");
        AssertEquals("<5-40>", re.ToString());
        AssertEquals("REGEXP_INTERVAL<5-40>\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        // TODO: numeric intervals are NFAs
        AutomatonTestUtil.AssertCleanNFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeDecimalInterval(5, 40, 0);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestTruncatedInterval()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("<1-");
        }));
    }

    public virtual void TestTruncatedInterval2()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("<1");
        }));
    }

    public virtual void TestEmptyInterval()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("<->");
        }));
    }

    public virtual void TestOptional()
    {
        RegExp re = new RegExp("a?");
        AssertEquals("(a)?", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_OPTIONAL", "  REGEXP_CHAR char=a\n"), re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Optional(Automata.MakeChar('a'));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestRepeat0()
    {
        RegExp re = new RegExp("a*");
        AssertEquals("(a)*", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_REPEAT", "  REGEXP_CHAR char=a\n"), re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Repeat(Automata.MakeChar('a'));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestRepeat1()
    {
        RegExp re = new RegExp("a+");
        AssertEquals("(a){1,}", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_REPEAT_MIN min=1", "  REGEXP_CHAR char=a\n"), re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        // not minimal, but close: minimal + 1
        AssertEquals(3, actual.GetNumStates());
        AutomatonTestUtil.AssertCleanDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Repeat(Automata.MakeChar('a'), 1);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestRepeatN()
    {
        RegExp re = new RegExp("a{5}");
        AssertEquals("(a){5,5}", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_REPEAT_MINMAX min=5 max=5", "  REGEXP_CHAR char=a\n"), re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Repeat(Automata.MakeChar('a'), 5, 5);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestRepeatNPlus()
    {
        RegExp re = new RegExp("a{5,}");
        AssertEquals("(a){5,}", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_REPEAT_MIN min=5", "  REGEXP_CHAR char=a\n"), re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        // not minimal, but close: minimal + 1
        AssertEquals(7, actual.GetNumStates());
        AutomatonTestUtil.AssertCleanDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Repeat(Automata.MakeChar('a'), 5);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestRepeatMN()
    {
        RegExp re = new RegExp("a{5,8}");
        AssertEquals("(a){5,8}", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_REPEAT_MINMAX min=5 max=8", "  REGEXP_CHAR char=a\n"), re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Repeat(Automata.MakeChar('a'), 5, 8);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestTruncatedRepeat()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("a{5,8");
        }));
    }

    public virtual void TestBogusRepeat()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("a{Z}");
        }));
    }

    public virtual void TestString()
    {
        RegExp re = new RegExp("boo");
        AssertEquals("\"boo\"", re.ToString());
        AssertEquals("REGEXP_STRING string=boo\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeString("boo");
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCaseInsensitiveString()
    {
        RegExp re = new RegExp("boo", RegExp.NONE, RegExp.ASCII_CASE_INSENSITIVE);
        AssertEquals("\"boo\"", re.ToString());
        AssertEquals("REGEXP_STRING string=boo\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton c1 = Operations.Union(ListUtils.Of(Automata.MakeChar('b'), Automata.MakeChar('B')));
        Lucene.Util.Automaton.Automaton c2 = Operations.Union(ListUtils.Of(Automata.MakeChar('o'), Automata.MakeChar('O')));
        Lucene.Util.Automaton.Automaton expected = Operations.Concatenate(ListUtils.Of(c1, c2, c2));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestExplicitString()
    {
        RegExp re = new RegExp("\"boo\"");
        AssertEquals("\"boo\"", re.ToString());
        AssertEquals("REGEXP_STRING string=boo\n", re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeString("boo");
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestNotTerminatedString()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("\"boo");
        }));
    }

    public virtual void TestConcatenation()
    {
        RegExp re = new RegExp("[b-c][e-f]");
        AssertEquals("[b-c][e-f]", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_CONCATENATION", "  REGEXP_CHAR_RANGE from=b to=c", "  REGEXP_CHAR_RANGE from=e to=f\n"), re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Concatenate(ListUtils.Of(Automata.MakeCharRange('b', 'c'), Automata.MakeCharRange('e', 'f')));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestIntersection()
    {
        RegExp re = new RegExp("[b-f]&[e-f]");
        AssertEquals("([b-f]&[e-f])", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_INTERSECTION", "  REGEXP_CHAR_RANGE from=b to=f", "  REGEXP_CHAR_RANGE from=e to=f\n"), re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Intersection(Automata.MakeCharRange('b', 'f'), Automata.MakeCharRange('e', 'f'));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestTruncatedIntersection()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("a&");
        }));
    }

    public virtual void TestTruncatedIntersectionParens()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("(a)&(");
        }));
    }

    public virtual void TestUnion()
    {
        RegExp re = new RegExp("[b-c]|[e-f]");
        AssertEquals("([b-c]|[e-f])", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_UNION", "  REGEXP_CHAR_RANGE from=b to=c", "  REGEXP_CHAR_RANGE from=e to=f\n"), re.ToStringTree());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Operations.Union(ListUtils.Of(Automata.MakeCharRange('b', 'c'), Automata.MakeCharRange('e', 'f')));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestTruncatedUnion()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("a|");
        }));
    }

    public virtual void TestTruncatedUnionParens()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("(a)|(");
        }));
    }

    public virtual void TestAutomaton()
    {
        AutomatonProvider myProvider = new AnonymousAutomatonProvider().GetAutomaton;
        RegExp re = new RegExp("<myletter>", RegExp.ALL);
        AssertEquals("<myletter>", re.ToString());
        AssertEquals("REGEXP_AUTOMATON\n", re.ToStringTree());
        AssertEquals(Set.Of("myletter"), re.GetIdentifiers());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton(myProvider);
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('z');
        AssertSameLanguage(expected, actual);
    }

    private sealed class AnonymousAutomatonProvider/* : AutomatonProvider*/
    {
        public Lucene.Util.Automaton.Automaton GetAutomaton(string name)
        {
            return Automata.MakeChar('z');
        }
    }

    public virtual void TestAutomatonMap()
    {
        RegExp re = new RegExp("<myletter>", RegExp.ALL);
        AssertEquals("<myletter>", re.ToString());
        AssertEquals("REGEXP_AUTOMATON\n", re.ToStringTree());
        AssertEquals(Set.Of("myletter"), re.GetIdentifiers());
        Lucene.Util.Automaton.Automaton actual = re.ToAutomaton(Map.Of("myletter", Automata.MakeChar('z')));
        AutomatonTestUtil.AssertMinimalDFA(actual);
        Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('z');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestAutomatonIOException()
    {
        AutomatonProvider myProvider = new AnonymousAutomatonProvider1().GetAutomaton;
        RegExp re = new RegExp("<myletter>", RegExp.ALL);
        AssertEquals("<myletter>", re.ToString());
        AssertEquals("REGEXP_AUTOMATON\n", re.ToStringTree());
        AssertEquals(Set.Of("myletter"), re.GetIdentifiers());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            re.ToAutomaton(myProvider);
        }));
    }

    private sealed class AnonymousAutomatonProvider1/* : AutomatonProvider*/
    {
        public Lucene.Util.Automaton.Automaton GetAutomaton(string name)
        {
            throw new System.IO.IOException("fake ioexception");
        }
    }

    public virtual void TestAutomatonNotFound()
    {
        RegExp re = new RegExp("<bogus>", RegExp.ALL);
        AssertEquals("<bogus>", re.ToString());
        AssertEquals("REGEXP_AUTOMATON\n", re.ToStringTree());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            re.ToAutomaton(Map.Of("myletter", Automata.MakeChar('z')));
        }));
    }

    public virtual void TestIllegalSyntaxFlags()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("bogus", int.MaxValue);
        }));
    }

    public virtual void TestIllegalMatchFlags()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("bogus", RegExp.ALL, 1);
        }));
    }

    private void AssertSameLanguage(Lucene.Util.Automaton.Automaton expected, Lucene.Util.Automaton.Automaton actual)
    {
        expected = Operations.Determinize(expected, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        actual = Operations.Determinize(actual, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        bool result = AutomatonTestUtil.SameLanguage(expected, actual);
        if (result == false)
        {
            DummySystem.@out.Println(expected.ToDot());
            DummySystem.@out.Println(actual.ToDot());
        }

        AssertTrue(result);
    }
}