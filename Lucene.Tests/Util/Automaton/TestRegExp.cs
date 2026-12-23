using Lucene.Tests.Util;
using Lucene.Util;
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
using Xunit.Internal;

using static System.MatcherAssert.Matchers;
namespace Lucene.Util.Automaton;
public class TestRegExp : LuceneTestCase
{
    /// <summary>
    /// Simple smoke test for regular expression.
    /// </summary>
    public virtual void TestSmoke()
    {
        RegExp r = new RegExp("a(b+|c+)d");
        Lucene.Util.Automaton.Automaton a = r.ToAutomaton();
        AssertTrue(a.IsDeterministic());
        CharacterRunAutomaton run = new CharacterRunAutomaton(a);
        AssertTrue(run.Run("abbbbbd"));
        AssertTrue(run.Run("acd"));
        AssertFalse(run.Run("ad"));
    }

    public virtual void TestUnicodeAsciiInsensitiveFlags()
    {
        RegExp r;
        // ASCII behaves appropriately with different flags
        r = new RegExp("A");
        AssertFalse(new CharacterRunAutomaton(r.ToAutomaton()).Run("a"));
        r = new RegExp("A", RegExp.ALL, RegExp.CASE_INSENSITIVE);
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("a"));
        r = new RegExp("A", RegExp.ALL, RegExp.ASCII_CASE_INSENSITIVE);
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("a"));
        r = new RegExp("A", RegExp.ALL, RegExp.ASCII_CASE_INSENSITIVE | RegExp.CASE_INSENSITIVE);
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("a"));
        // class 1 Unicode characters behaves appropriately with different flags
        r = new RegExp("Σ");
        AssertFalse(new CharacterRunAutomaton(r.ToAutomaton()).Run("σ"));
        AssertFalse(new CharacterRunAutomaton(r.ToAutomaton()).Run("ς"));
        r = new RegExp("σ");
        AssertFalse(new CharacterRunAutomaton(r.ToAutomaton()).Run("ς"));
        r = new RegExp("Σ", RegExp.ALL, RegExp.ASCII_CASE_INSENSITIVE);
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("σ"));
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("ς"));
        r = new RegExp("σ", RegExp.ALL, RegExp.ASCII_CASE_INSENSITIVE);
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("ς"));
        r = new RegExp("Σ", RegExp.ALL, RegExp.CASE_INSENSITIVE);
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("σ"));
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("ς"));
        r = new RegExp("σ", RegExp.ALL, RegExp.CASE_INSENSITIVE);
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("ς"));
        r = new RegExp("Σ", RegExp.ALL, RegExp.ASCII_CASE_INSENSITIVE | RegExp.CASE_INSENSITIVE);
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("σ"));
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("ς"));
        r = new RegExp("σ", RegExp.ALL, RegExp.ASCII_CASE_INSENSITIVE | RegExp.CASE_INSENSITIVE);
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("ς"));
        // class 2 Unicode characters behaves appropriately with different flags
        r = new RegExp("ῼ", RegExp.ALL, RegExp.CASE_INSENSITIVE);
        AssertTrue(new CharacterRunAutomaton(r.ToAutomaton()).Run("ῳ"));
        r = new RegExp("ῼ", RegExp.ALL, RegExp.CASE_INSENSITIVE);
        AssertFalse(new CharacterRunAutomaton(r.ToAutomaton()).Run("ΩΙ")); // Java's "ῼ".toUpperCase(), .NET has no upper case of more than one letter
        // class 3 Unicode characters behaves appropriately with different flags
        r = new RegExp("ﬗ", RegExp.ALL, RegExp.CASE_INSENSITIVE);
        AssertFalse(new CharacterRunAutomaton(r.ToAutomaton()).Run("ՄԽ")); // Java's "ﬗ".toUpperCase()
    }

    // LUCENE-6046
    public virtual void TestRepeatWithEmptyString()
    {
        Lucene.Util.Automaton.Automaton a = new RegExp("[^y]*{1,2}").ToAutomaton();
        // paranoia:
        AssertThat(a, HasToString(Not(EmptyString())));
    }

    public virtual void TestRepeatWithEmptyLanguage()
    {
        Lucene.Util.Automaton.Automaton a = new RegExp("#*").ToAutomaton();
        // paranoia:
        AssertThat(a, HasToString(Not(EmptyString())));
        a = new RegExp("#+").ToAutomaton();
        AssertThat(a, HasToString(Not(EmptyString())));
        a = new RegExp("#{2,10}").ToAutomaton();
        AssertThat(a, HasToString(Not(EmptyString())));
        a = new RegExp("#?").ToAutomaton();
        AssertThat(a, HasToString(Not(EmptyString())));
    }

    internal bool caseSensitiveQuery = true;
    internal bool unicodeCaseQuery = true;
    public virtual void TestCoreJavaParity()
    {
        // Generate random doc values and random regular expressions
        // and check for same matching behaviour as Java's Pattern class.
        for (int i = 0; i < 1000; i++)
        {
            caseSensitiveQuery = true;
            CheckRandomExpression(RandomDocValue(1 + Random().NextInt(30), false));
        }

        for (int i = 0; i < 1000; i++)
        {
            caseSensitiveQuery = true;
            unicodeCaseQuery = true;
            CheckRandomExpression(RandomDocValue(1 + Random().NextInt(30), true));
        }
    }

    public virtual void TestIllegalBackslashChars()
    {
        string illegalChars = "abcefghijklmnopqrtuvxyzABCEFGHIJKLMNOPQRTUVXYZ";
        for (int i = 0; i < illegalChars.Length; i++)
        {
            string illegalExpression = "\\" + illegalChars.CharAt(i);
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
            {
                new RegExp(illegalExpression);
            }));
            AssertThat(expected.GetMessage(), ContainsString("invalid character class"));
        }
    }

    public virtual void TestLegalBackslashChars()
    {
        string legalChars = "dDsSWw0123456789[]*&^$@!{}\\/";
        for (int i = 0; i < legalChars.Length; i++)
        {
            string legalExpression = "\\" + legalChars.CharAt(i);
            new RegExp(legalExpression);
        }
    }

    public virtual void TestParseIllegalRepeatExp()
    {
        // out of order
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new RegExp("a{99,11}");
        }));
        AssertThat(expected.GetMessage(), ContainsString("out of order"));
    }

    internal static string RandomDocValue(int minLength, bool includeUnicode)
    {
        string charPalette = "AAAaaaBbbCccc123456 \t";
        if (includeUnicode)
        {
            charPalette += "Σσςῼῳ";
        }

        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < minLength; i++)
        {
            sb.Append(charPalette.CharAt(RandomInt(charPalette.Length - 1)));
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
        int substitutionPoint = RandomInt(docValue.Length - 1);
        int substitutionLength = 1 + RandomInt(Math.Min(10, docValue.Length - substitutionPoint));
        // Add any head to the result, unchanged
        if (substitutionPoint > 0)
        {
            result.Append(docValue, 0, substitutionPoint);
        }

        // Modify the middle...
        string replacementPart = docValue.Substring(substitutionPoint, substitutionLength);
        int mutation = Random().NextInt(15);
        switch (mutation)
        {
            case 0:
                // OR with random alpha of same length
                result.Append("(" + replacementPart + "|d" + RandomDocValue(replacementPart.Length, false) + ")");
                break;
            case 1:
                // OR with non-existent value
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
                result.Append(".{1," + replacementPart.Length + "}");
                break;
            case 6:
                // replace all chars with .
                result.Append(".".Repeat(replacementPart.Length));
                break;
            case 7:
                // OR with uppercase chars eg [aA] (many of these sorts of expression in the wild..
                char[] chars = replacementPart.ToCharArray();
                foreach (char c in chars)
                {
                    result.Append("[" + c + CharUtils.ToUpper(c) + "]");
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
                    if (Character.IsLower(p))
                    {
                        switchedP = CharUtils.ToUpper(p);
                    }
                    else
                    {
                        switchedP = CharUtils.ToLower(p);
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
        if (substitutionPoint + substitutionLength <= docValue.Length - 1)
        {
            result.Append(docValue.Substring(substitutionPoint + substitutionLength));
        }

        string regexPattern = result.ToString();
        // Assert our randomly generated regex actually matches the provided raw input using java's
        // expression matcher
        // For .NET the final sigma is no other case of sigma, for Java and Lucene it is.
        Regex pattern = caseSensitiveQuery ? new Regex($"\\A(?:{regexPattern})\\z") : new Regex($"\\A(?:{regexPattern.Replace('ς', 'σ')})\\z", RegexOptions.IgnoreCase);
        AssertTrue($"[{docValue}] should match regex [{regexPattern}]", pattern.IsMatch(caseSensitiveQuery ? docValue : docValue.Replace('ς', 'σ')));
        int matchFlags = caseSensitiveQuery ? 0 : RegExp.ASCII_CASE_INSENSITIVE | RegExp.CASE_INSENSITIVE;
        RegExp regex = new RegExp(regexPattern, RegExp.ALL, matchFlags);
        Lucene.Util.Automaton.Automaton automaton = Operations.Determinize(regex.ToAutomaton(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        ByteRunAutomaton bytesMatcher = new ByteRunAutomaton(automaton);
        BytesRef br = NewBytesRef(docValue);
        AssertTrue("[" + regexPattern + "]should match [" + docValue + "]" + substitutionPoint + "-" + substitutionLength + "/" + docValue.Length, ((ByteRunnable)bytesMatcher).Run(br.bytes, br.offset, br.length));
        if (caseSensitiveQuery == false)
        {
            RegExp caseSensitiveRegex = new RegExp(regexPattern);
            Lucene.Util.Automaton.Automaton csAutomaton = caseSensitiveRegex.ToAutomaton();
            csAutomaton = Operations.Determinize(csAutomaton, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
            ByteRunAutomaton csBytesMatcher = new ByteRunAutomaton(csAutomaton);
            AssertFalse("[" + regexPattern + "] with case sensitive setting should not match [" + docValue + "]", ((ByteRunnable)csBytesMatcher).Run(br.bytes, br.offset, br.length));
        }

        return regexPattern;
    }

    public virtual void TestRegExpNoStackOverflow()
    {
        new RegExp("(a)|".Repeat(50000) + "(a)");
    }
}