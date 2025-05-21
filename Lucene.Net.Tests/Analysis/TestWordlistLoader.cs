using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Analysis;
public class TestWordlistLoader : LuceneTestCase
{
    public virtual void TestWordlistLoading()
    {
        string s = "ONE\n  two \nthree\n\n";
        CharArraySet wordSet1 = WordlistLoader.GetWordSet(new System.IO.StringReader(s));
        CheckSet(wordSet1);
        CharArraySet wordSet2 = WordlistLoader.GetWordSet(new System.IO.StreamReader(new System.IO.StringReader(s)));
        CheckSet(wordSet2);
    }

    public virtual void TestComments()
    {
        string s = "ONE\n  two \nthree\n#comment";
        CharArraySet wordSet1 = WordlistLoader.GetWordSet(new System.IO.StringReader(s), "#");
        CheckSet(wordSet1);
        AssertFalse(wordSet1.Contains("#comment"));
        AssertFalse(wordSet1.Contains("comment"));
    }

    private void CheckSet(CharArraySet wordset)
    {
        AssertEquals(3, wordset.Count);
        // case is not modified
        AssertTrue(wordset.Contains("ONE"));
        // surrounding whitespace is removed
        AssertTrue(wordset.Contains("two"));
        AssertTrue(wordset.Contains("three"));
        AssertFalse(wordset.Contains("four"));
    }

    /// <summary>
    /// Test stopwords in snowball format
    /// </summary>
    public virtual void TestSnowballListLoading()
    {
        string s = "|comment\n" + " |comment\n" + "\n" + "  \t\n" + " |comment | comment\n" + "ONE\n" + "   two   \n" + " three   four five \n" + "six seven | comment\n";
        // multiple stopwords + comment
        CharArraySet wordset = WordlistLoader.GetSnowballWordSet(new System.IO.StringReader(s));
        AssertEquals(7, wordset.Count);
        AssertTrue(wordset.Contains("ONE"));
        AssertTrue(wordset.Contains("two"));
        AssertTrue(wordset.Contains("three"));
        AssertTrue(wordset.Contains("four"));
        AssertTrue(wordset.Contains("five"));
        AssertTrue(wordset.Contains("six"));
        AssertTrue(wordset.Contains("seven"));
    }

    public virtual void TestGetLines()
    {
        string s = "One \n#Comment \n \n Two \n  Three  \n";
        Charset charset = StandardCharsets.UTF_8;
        byte[] sByteArr = s.GetBytes(charset);
        System.IO.Stream sInputStream = new System.IO.MemoryStream(sByteArr);
        IList<string> lines = WordlistLoader.GetLines(sInputStream, charset);
        AssertEquals(3, lines.Count);
        AssertEquals("One", lines[0]);
        AssertEquals("Two", lines[1]);
        AssertEquals("Three", lines[2]);
    }
}