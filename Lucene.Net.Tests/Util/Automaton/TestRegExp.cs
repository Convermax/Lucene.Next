using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Tests.Util.Automaton;
using Org.Apache.Lucene.Util;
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
public class TestRegExp : LuceneTestCase
{
    /// <summary>
    /// Simple smoke test for regular expression.
    /// </summary>
    public virtual void TestSmoke()
    {
        RegExp r = new RegExp("a(b+|c+)d");
        Org.Apache.Lucene.Util.Automaton.Automaton a = r.ToAutomaton();
        AssertTrue(a.IsDeterministic());
        CharacterRunAutomaton run = new CharacterRunAutomaton(a);
        AssertTrue(run.Run("abbbbbd"));
        AssertTrue(run.Run("acd"));
        AssertFalse(run.Run("ad"));
    }

    // LUCENE-6046
    public virtual void TestRepeatWithEmptyString()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a = new RegExp("[^y]*{1,2}").ToAutomaton();
        // paranoia:
        AssertTrue(a.ToString().Length() > 0);
    }

    public virtual void TestRepeatWithEmptyLanguage()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a = new RegExp("#*").ToAutomaton();
        // paranoia:
        AssertTrue(a.ToString().Length() > 0);
        a = new RegExp("#+").ToAutomaton();
        AssertTrue(a.ToString().Length() > 0);
        a = new RegExp("#{2,10}").ToAutomaton();
        AssertTrue(a.ToString().Length() > 0);
        a = new RegExp("#?").ToAutomaton();
        AssertTrue(a.ToString().Length() > 0);
    }

    internal bool caseSensitiveQuery = true;
    public virtual void TestCoreJavaParity()
    {
        // Generate random doc values and random regular expressions
        // and check for same matching behaviour as Java's Pattern class.
        for (int i = 0; i < 1000; i++)
        {
            caseSensitiveQuery = true;
            CheckRandomExpression(RandomDocValue(1 + Random().NextInt(30)));
        }
    }

    public virtual void TestIllegalBackslashChars()
    {
        string illegalChars = "abcefghijklmnopqrtuvxyzABCEFGHIJKLMNOPQRTUVXYZ";
        for (int i = 0; i < illegalChars.Length(); i++)
        {
            string illegalExpression = "\\" + illegalChars.CharAt(i);
            ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
            {
                new RegExp(illegalExpression);
            }));
            AssertTrue(expected.GetMessage().Contains("invalid character class"));
        }
    }

    public virtual void TestLegalBackslashChars()
    {
        string legalChars = "dDsSWw0123456789[]*&^$@!{}\\/";
        for (int i = 0; i < legalChars.Length(); i++)
        {
            string legalExpression = "\\" + legalChars.CharAt(i);
            new RegExp(legalExpression);
        }
    }

    public virtual void TestParseIllegalRepeatExp()
    {
        // out of order
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new RegExp("a{99,11}");
        }));
        AssertTrue(expected.GetMessage().Contains("out of order"));
    }

    internal static string RandomDocValue(int minLength)
    {
        string charPalette = "AAAaaaBbbCccc123456 \t";
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < minLength; i++)
        {
            sb.Append(charPalette.CharAt(RandomInt(charPalette.Length() - 1)));
        }

        return sb.ToString();
    }

    private static int RandomInt(int bound)
    {
        return bound == 0 ? 0 : Random().NextInt(bound);
    }

    protected virtual string CheckRandomExpression(string docValue)
    {
        // Generate and test a random regular expression which should match the given docValue
        StringBuilder result = new StringBuilder();
        // Pick a part of the string to change
        int substitutionPoint = RandomInt(docValue.Length() - 1);
        int substitutionLength = 1 + RandomInt(Math.Min(10, docValue.Length() - substitutionPoint));
        // Add any head to the result, unchanged
        if (substitutionPoint > 0)
        {
            result.Append(docValue, 0, substitutionPoint);
        }

        // Modify the middle...
        string replacementPart = docValue.Substring(substitutionPoint, substitutionPoint + substitutionLength);
        int mutation = Random().NextInt(15);
        switch (mutation)
        {
            case 0:
                // OR with random alpha of same length
                result.Append("(" + replacementPart + "|d" + RandomDocValue(replacementPart.Length()) + ")");
                break;
            case 1:
                // OR with non-existant value
                result.Append("(" + replacementPart + "|doesnotexist)");
                break;
            case 2:
                // OR with another randomised regex (used to create nested levels of expression).
                result.Append("(" + CheckRandomExpression(replacementPart) + "|doesnotexist)");
                break;
            case 3:
                // Star-replace all ab sequences.
                result.Append(replacementPart.Replace("ab", ".*"));
                break;
            case 4:
                // .-replace all b chars
                result.Append(replacementPart.Replace("b", "."));
                break;
            case 5:
                // length-limited stars {1,2}
                result.Append(".{1," + replacementPart.Length() + "}");
                break;
            case 6:
                // replace all chars with .
                result.Append(".".Repeat(replacementPart.Length()));
                break;
            case 7:
                // OR with uppercase chars eg [aA] (many of these sorts of expression in the wild..
                char[] chars = replacementPart.ToCharArray();
                foreach (char c in chars)
                {
                    result.Append("[" + c + Character.ToUpperCase(c) + "]");
                }

                break;
            case 8:
                // NOT a character - replace all b's with "not a"
                result.Append(replacementPart.Replace("b", "[^a]"));
                break;
            case 9:
                // Make whole part repeatable 1 or more times
                result.Append("(" + replacementPart + ")+");
                break;
            case 10:
                // Make whole part repeatable 0 or more times
                result.Append("(" + replacementPart + ")?");
                break;
            case 11:
                // Make any digits replaced by character class
                result.Append(replacementPart.ReplaceAll("\\d", "\\\\d"));
                break;
            case 12:
                // Make any whitespace chars replaced by not word class
                result.Append(replacementPart.ReplaceAll("\\s", "\\\\W"));
                break;
            case 13:
                // Make any whitespace chars replace by whitespace class
                result.Append(replacementPart.ReplaceAll("\\s", "\\\\s"));
                break;
            case 14:
                // Switch case of characters
                StringBuilder switchedCase = new StringBuilder();
                replacementPart.CodePoints().ForEach(((p) =>
                {
                    int switchedP = p;
                    if (Character.IsLowerCase(p))
                    {
                        switchedP = Character.ToUpperCase(p);
                    }
                    else
                    {
                        switchedP = Character.ToLowerCase(p);
                    }

                    switchedCase.AppendCodePoint(switchedP);
                    if (p != switchedP)
                    {
                        caseSensitiveQuery = false;
                    }
                }));
                result.Append(switchedCase.ToString());
                break;
            default:
                break;
        }

        // add any remaining tail, unchanged
        if (substitutionPoint + substitutionLength <= docValue.Length() - 1)
        {
            result.Append(docValue.Substring(substitutionPoint + substitutionLength));
        }

        string regexPattern = result.ToString();
        // Assert our randomly generated regex actually matches the provided raw input using java's
        // expression matcher
        Regex pattern = caseSensitiveQuery ? Pattern.Compile(regexPattern) : Pattern.Compile(regexPattern, Pattern.CASE_INSENSITIVE);
        Matcher matcher = pattern.Matcher(docValue);
        AssertTrue("Java regex " + regexPattern + " did not match doc value " + docValue, matcher.Matches());
        int matchFlags = caseSensitiveQuery ? 0 : RegExp.ASCII_CASE_INSENSITIVE;
        RegExp regex = new RegExp(regexPattern, RegExp.ALL, matchFlags);
        Org.Apache.Lucene.Util.Automaton.Automaton automaton = Operations.Determinize(regex.ToAutomaton(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        ByteRunAutomaton bytesMatcher = new ByteRunAutomaton(automaton);
        BytesRef br = NewBytesRef(docValue);
        AssertTrue("[" + regexPattern + "]should match [" + docValue + "]" + substitutionPoint + "-" + substitutionLength + "/" + docValue.Length(), bytesMatcher.Run(br.bytes, br.offset, br.length));
        if (caseSensitiveQuery == false)
        {
            RegExp caseSensitiveRegex = new RegExp(regexPattern);
            Org.Apache.Lucene.Util.Automaton.Automaton csAutomaton = caseSensitiveRegex.ToAutomaton();
            csAutomaton = Operations.Determinize(csAutomaton, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
            ByteRunAutomaton csBytesMatcher = new ByteRunAutomaton(csAutomaton);
            AssertFalse("[" + regexPattern + "] with case sensitive setting should not match [" + docValue + "]", csBytesMatcher.Run(br.bytes, br.offset, br.length));
        }

        return regexPattern;
    }

    public virtual void TestRegExpNoStackOverflow()
    {
        new RegExp("(a)|".Repeat(50000) + "(a)");
    }

    /// <summary>
    /// Tests the deprecate complement flag. Keep the simple test only, no random tests to let it cause
    /// us pain.
    /// </summary>
    /// <remarks>@deprecatedRemove in Lucene 11</remarks>
    [Obsolete("Obsolete")]
    public virtual void TestDeprecatedComplement()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Complement(Automata.MakeString("abcd"), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        Org.Apache.Lucene.Util.Automaton.Automaton actual = new RegExp("~(abcd)", RegExp.DEPRECATED_COMPLEMENT).ToAutomaton();
        AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
    }
}