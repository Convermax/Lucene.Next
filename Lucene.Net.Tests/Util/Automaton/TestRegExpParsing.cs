using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Tests.Util.Automaton;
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
public class TestRegExpParsing : LuceneTestCase
{
    public virtual void TestAnyChar()
    {
        RegExp re = new RegExp(".");
        AssertEquals(".", re.ToString());
        AssertEquals("REGEXP_ANYCHAR\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeAnyChar();
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestAnyString()
    {
        RegExp re = new RegExp("@", RegExp.ANYSTRING);
        AssertEquals("@", re.ToString());
        AssertEquals("REGEXP_ANYSTRING\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeAnyString();
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestChar()
    {
        RegExp re = new RegExp("c");
        AssertEquals("\\c", re.ToString());
        AssertEquals("REGEXP_CHAR char=c\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('c');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCaseInsensitiveChar()
    {
        RegExp re = new RegExp("c", RegExp.NONE, RegExp.ASCII_CASE_INSENSITIVE);
        AssertEquals("\\c", re.ToString());
        AssertEquals("REGEXP_CHAR char=c\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Union(Automata.MakeChar('c'), Automata.MakeChar('C'));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCaseInsensitiveCharUpper()
    {
        RegExp re = new RegExp("C", RegExp.NONE, RegExp.ASCII_CASE_INSENSITIVE);
        AssertEquals("\\C", re.ToString());
        AssertEquals("REGEXP_CHAR char=C\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Union(Automata.MakeChar('c'), Automata.MakeChar('C'));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCaseInsensitiveCharNotSensitive()
    {
        RegExp re = new RegExp("4", RegExp.NONE, RegExp.ASCII_CASE_INSENSITIVE);
        AssertEquals("\\4", re.ToString());
        AssertEquals("REGEXP_CHAR char=4\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('4');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCaseInsensitiveCharNonAscii()
    {
        RegExp re = new RegExp("Ж", RegExp.NONE, RegExp.ASCII_CASE_INSENSITIVE);
        AssertEquals("\\Ж", re.ToString());
        AssertEquals("REGEXP_CHAR char=Ж\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('Ж');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestNegatedChar()
    {
        RegExp re = new RegExp("[^c]");
        // TODO: would be nice to emit negated class rather than this
        AssertEquals("(.&~(\\c))", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_INTERSECTION", "  REGEXP_ANYCHAR", "  REGEXP_COMPLEMENT", "    REGEXP_CHAR char=c\n"), re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Union(Automata.MakeCharRange(0, 'b'), Automata.MakeCharRange('d', int.MaxValue));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCharRange()
    {
        RegExp re = new RegExp("[b-d]");
        AssertEquals("[\\b-\\d]", re.ToString());
        AssertEquals("REGEXP_CHAR_RANGE from=b to=d\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeCharRange('b', 'd');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestNegatedCharRange()
    {
        RegExp re = new RegExp("[^b-d]");
        // TODO: would be nice to emit negated class rather than this
        AssertEquals("(.&~([\\b-\\d]))", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_INTERSECTION", "  REGEXP_ANYCHAR", "  REGEXP_COMPLEMENT", "    REGEXP_CHAR_RANGE from=b to=d\n"), re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Union(Automata.MakeCharRange(0, 'a'), Automata.MakeCharRange('e', int.MaxValue));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestIllegalCharRange()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("[z-a]");
        }));
    }

    public virtual void TestCharClassDigit()
    {
        RegExp re = new RegExp("[\\d]");
        AssertEquals("\\d", re.ToString());
        AssertEquals("REGEXP_PRE_CLASS class=\\d\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeCharRange('0', '9');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCharClassNonDigit()
    {
        RegExp re = new RegExp("[\\D]");
        AssertEquals("\\D", re.ToString());
        AssertEquals("REGEXP_PRE_CLASS class=\\D\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Minus(Automata.MakeAnyChar(), Automata.MakeCharRange('0', '9'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCharClassWhitespace()
    {
        RegExp re = new RegExp("[\\s]");
        AssertEquals("\\s", re.ToString());
        AssertEquals("REGEXP_PRE_CLASS class=\\s\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeChar(' ');
        expected = Operations.Union(expected, Automata.MakeChar('\n'));
        expected = Operations.Union(expected, Automata.MakeChar('\r'));
        expected = Operations.Union(expected, Automata.MakeChar('\t'));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCharClassNonWhitespace()
    {
        RegExp re = new RegExp("[\\S]");
        AssertEquals("\\S", re.ToString());
        AssertEquals("REGEXP_PRE_CLASS class=\\S\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeAnyChar();
        expected = Operations.Minus(expected, Automata.MakeChar(' '), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        expected = Operations.Minus(expected, Automata.MakeChar('\n'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        expected = Operations.Minus(expected, Automata.MakeChar('\r'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        expected = Operations.Minus(expected, Automata.MakeChar('\t'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCharClassWord()
    {
        RegExp re = new RegExp("[\\w]");
        AssertEquals("\\w", re.ToString());
        AssertEquals("REGEXP_PRE_CLASS class=\\w\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeCharRange('a', 'z');
        expected = Operations.Union(expected, Automata.MakeCharRange('A', 'Z'));
        expected = Operations.Union(expected, Automata.MakeCharRange('0', '9'));
        expected = Operations.Union(expected, Automata.MakeChar('_'));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCharClassNonWord()
    {
        RegExp re = new RegExp("[\\W]");
        AssertEquals("\\W", re.ToString());
        AssertEquals("REGEXP_PRE_CLASS class=\\W\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeAnyChar();
        expected = Operations.Minus(expected, Automata.MakeCharRange('a', 'z'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        expected = Operations.Minus(expected, Automata.MakeCharRange('A', 'Z'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        expected = Operations.Minus(expected, Automata.MakeCharRange('0', '9'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        expected = Operations.Minus(expected, Automata.MakeChar('_'), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestTruncatedCharClass()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("[b-d");
        }));
    }

    public virtual void TestBogusCharClass()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("[\\q]");
        }));
    }

    public virtual void TestExcapedNotCharClass()
    {
        RegExp re = new RegExp("[\\?]");
        AssertEquals("\\?", re.ToString());
        AssertEquals("REGEXP_CHAR char=?\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('?');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestExcapedSlashNotCharClass()
    {
        RegExp re = new RegExp("[\\\\]");
        AssertEquals("\\\\", re.ToString());
        AssertEquals("REGEXP_CHAR char=\\\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('\\');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestEmpty()
    {
        RegExp re = new RegExp("#", RegExp.EMPTY);
        AssertEquals("#", re.ToString());
        AssertEquals("REGEXP_EMPTY\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeEmpty();
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestInterval()
    {
        RegExp re = new RegExp("<5-40>");
        AssertEquals("<5-40>", re.ToString());
        AssertEquals("REGEXP_INTERVAL<5-40>\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeDecimalInterval(5, 40, 0);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestBackwardsInterval()
    {
        RegExp re = new RegExp("<40-5>");
        AssertEquals("<5-40>", re.ToString());
        AssertEquals("REGEXP_INTERVAL<5-40>\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeDecimalInterval(5, 40, 0);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestTruncatedInterval()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("<1-");
        }));
    }

    public virtual void TestTruncatedInterval2()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("<1");
        }));
    }

    public virtual void TestEmptyInterval()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("<->");
        }));
    }

    public virtual void TestOptional()
    {
        RegExp re = new RegExp("a?");
        AssertEquals("(\\a)?", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_OPTIONAL", "  REGEXP_CHAR char=a\n"), re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Optional(Automata.MakeChar('a'));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestRepeat0()
    {
        RegExp re = new RegExp("a*");
        AssertEquals("(\\a)*", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_REPEAT", "  REGEXP_CHAR char=a\n"), re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Repeat(Automata.MakeChar('a'));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestRepeat1()
    {
        RegExp re = new RegExp("a+");
        AssertEquals("(\\a){1,}", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_REPEAT_MIN min=1", "  REGEXP_CHAR char=a\n"), re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Repeat(Automata.MakeChar('a'), 1);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestRepeatN()
    {
        RegExp re = new RegExp("a{5}");
        AssertEquals("(\\a){5,5}", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_REPEAT_MINMAX min=5 max=5", "  REGEXP_CHAR char=a\n"), re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Repeat(Automata.MakeChar('a'), 5, 5);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestRepeatNPlus()
    {
        RegExp re = new RegExp("a{5,}");
        AssertEquals("(\\a){5,}", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_REPEAT_MIN min=5", "  REGEXP_CHAR char=a\n"), re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Repeat(Automata.MakeChar('a'), 5);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestRepeatMN()
    {
        RegExp re = new RegExp("a{5,8}");
        AssertEquals("(\\a){5,8}", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_REPEAT_MINMAX min=5 max=8", "  REGEXP_CHAR char=a\n"), re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Repeat(Automata.MakeChar('a'), 5, 8);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestTruncatedRepeat()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("a{5,8");
        }));
    }

    public virtual void TestBogusRepeat()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("a{Z}");
        }));
    }

    public virtual void TestString()
    {
        RegExp re = new RegExp("boo");
        AssertEquals("\"boo\"", re.ToString());
        AssertEquals("REGEXP_STRING string=boo\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeString("boo");
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestCaseInsensitiveString()
    {
        RegExp re = new RegExp("boo", RegExp.NONE, RegExp.ASCII_CASE_INSENSITIVE);
        AssertEquals("\"boo\"", re.ToString());
        AssertEquals("REGEXP_STRING string=boo\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton c1 = Operations.Union(Automata.MakeChar('b'), Automata.MakeChar('B'));
        Org.Apache.Lucene.Util.Automaton.Automaton c2 = Operations.Union(Automata.MakeChar('o'), Automata.MakeChar('O'));
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Concatenate(c1, c2);
        expected = Operations.Concatenate(expected, c2);
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestExplicitString()
    {
        RegExp re = new RegExp("\"boo\"");
        AssertEquals("\"boo\"", re.ToString());
        AssertEquals("REGEXP_STRING string=boo\n", re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeString("boo");
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestNotTerminatedString()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("\"boo");
        }));
    }

    public virtual void TestConcatenation()
    {
        RegExp re = new RegExp("[b-c][e-f]");
        AssertEquals("[\\b-\\c][\\e-\\f]", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_CONCATENATION", "  REGEXP_CHAR_RANGE from=b to=c", "  REGEXP_CHAR_RANGE from=e to=f\n"), re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Concatenate(Automata.MakeCharRange('b', 'c'), Automata.MakeCharRange('e', 'f'));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestIntersection()
    {
        RegExp re = new RegExp("[b-f]&[e-f]");
        AssertEquals("([\\b-\\f]&[\\e-\\f])", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_INTERSECTION", "  REGEXP_CHAR_RANGE from=b to=f", "  REGEXP_CHAR_RANGE from=e to=f\n"), re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Intersection(Automata.MakeCharRange('b', 'f'), Automata.MakeCharRange('e', 'f'));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestTruncatedIntersection()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("a&");
        }));
    }

    public virtual void TestTruncatedIntersectionParens()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("(a)&(");
        }));
    }

    public virtual void TestUnion()
    {
        RegExp re = new RegExp("[b-c]|[e-f]");
        AssertEquals("([\\b-\\c]|[\\e-\\f])", re.ToString());
        AssertEquals(String.Join("\n", "REGEXP_UNION", "  REGEXP_CHAR_RANGE from=b to=c", "  REGEXP_CHAR_RANGE from=e to=f\n"), re.ToStringTree());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton();
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Union(Automata.MakeCharRange('b', 'c'), Automata.MakeCharRange('e', 'f'));
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestTruncatedUnion()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("a|");
        }));
    }

    public virtual void TestTruncatedUnionParens()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("(a)|(");
        }));
    }

    public virtual void TestAutomaton()
    {
        AutomatonProvider myProvider = new AnonymousAutomatonProvider();
        RegExp re = new RegExp("<myletter>", RegExp.ALL);
        AssertEquals("<myletter>", re.ToString());
        AssertEquals("REGEXP_AUTOMATON\n", re.ToStringTree());
        AssertEquals(Set.Of("myletter"), re.GetIdentifiers());
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton(myProvider);
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('z');
        AssertSameLanguage(expected, actual);
    }

    private sealed class AnonymousAutomatonProvider : AutomatonProvider
    {
        public Org.Apache.Lucene.Util.Automaton.Automaton GetAutomaton(string name)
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
        Org.Apache.Lucene.Util.Automaton.Automaton actual = re.ToAutomaton(Map.Of("myletter", Automata.MakeChar('z')));
        AssertTrue(actual.IsDeterministic());
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Automata.MakeChar('z');
        AssertSameLanguage(expected, actual);
    }

    public virtual void TestAutomatonIOException()
    {
        AutomatonProvider myProvider = new AnonymousAutomatonProvider1();
        RegExp re = new RegExp("<myletter>", RegExp.ALL);
        AssertEquals("<myletter>", re.ToString());
        AssertEquals("REGEXP_AUTOMATON\n", re.ToStringTree());
        AssertEquals(Set.Of("myletter"), re.GetIdentifiers());
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            re.ToAutomaton(myProvider);
        }));
    }

    private sealed class AnonymousAutomatonProvider1 : AutomatonProvider
    {
        public Org.Apache.Lucene.Util.Automaton.Automaton GetAutomaton(string name)
        {
            throw new System.IO.IOException("fake ioexception");
        }
    }

    public virtual void TestAutomatonNotFound()
    {
        RegExp re = new RegExp("<bogus>", RegExp.ALL);
        AssertEquals("<bogus>", re.ToString());
        AssertEquals("REGEXP_AUTOMATON\n", re.ToStringTree());
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            re.ToAutomaton(Map.Of("myletter", Automata.MakeChar('z')));
        }));
    }

    public virtual void TestIllegalSyntaxFlags()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("bogus", int.MaxValue);
        }));
    }

    public virtual void TestIllegalMatchFlags()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("bogus", RegExp.ALL, 1);
        }));
    }

    private void AssertSameLanguage(Org.Apache.Lucene.Util.Automaton.Automaton expected, Org.Apache.Lucene.Util.Automaton.Automaton actual)
    {
        expected = Operations.Determinize(expected, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        actual = Operations.Determinize(actual, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        bool result = AutomatonTestUtil.SameLanguage(expected, actual);
        if (result == false)
        {
            System.@out.Println(expected.ToDot());
            System.@out.Println(actual.ToDot());
        }

        AssertTrue(result);
    }
}