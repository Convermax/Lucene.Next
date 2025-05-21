using static Org.Apache.Lucene.Util.Automaton.Operations;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util.Automaton;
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

namespace Org.Apache.Lucene.Search;
public class TestRegexpQuery : LuceneTestCase
{
    private IndexSearcher searcher;
    private IndexReader reader;
    private Org.Apache.Lucene.Store.Directory directory;
    private static readonly string FN = "field";
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField(FN, "the quick brown fox jumps over the lazy ??? dog 493432 49344 [foo] 12.3 \\", Field.Store.NO));
        writer.AddDocument(doc);
        reader = writer.GetReader();
        writer.Dispose();
        searcher = NewSearcher(reader);
    }

    public override void TearDown()
    {
        reader.Dispose();
        directory.Dispose();
        base.TearDown();
    }

    private Term NewTerm(string value)
    {
        return new Term(FN, value);
    }

    private long RegexQueryNrHits(string regex)
    {
        RegexpQuery query = new RegexpQuery(NewTerm(regex));
        return searcher.Count(query);
    }

    private long CaseInsensitiveRegexQueryNrHits(string regex)
    {
        RegexpQuery query = new RegexpQuery(NewTerm(regex), RegExp.ALL, RegExp.ASCII_CASE_INSENSITIVE, RegexpQuery.DEFAULT_PROVIDER, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE, Random().NextBoolean());
        return searcher.Count(query);
    }

    public virtual void TestRegex1()
    {
        AssertEquals(1, RegexQueryNrHits("q.[aeiou]c.*"));
    }

    public virtual void TestRegex2()
    {
        AssertEquals(0, RegexQueryNrHits(".[aeiou]c.*"));
    }

    public virtual void TestRegex3()
    {
        AssertEquals(0, RegexQueryNrHits("q.[aeiou]c"));
    }

    public virtual void TestNumericRange()
    {
        AssertEquals(1, RegexQueryNrHits("<420000-600000>"));
        AssertEquals(0, RegexQueryNrHits("<493433-600000>"));
    }

    public virtual void TestCharacterClasses()
    {
        AssertEquals(0, RegexQueryNrHits("\\d"));
        AssertEquals(1, RegexQueryNrHits("\\d*"));
        AssertEquals(1, RegexQueryNrHits("\\d{6}"));
        AssertEquals(1, RegexQueryNrHits("[a\\d]{6}"));
        AssertEquals(1, RegexQueryNrHits("\\d{2,7}"));
        AssertEquals(0, RegexQueryNrHits("\\d{4}"));
        AssertEquals(0, RegexQueryNrHits("\\dog"));
        AssertEquals(1, RegexQueryNrHits("493\\d32"));
        AssertEquals(1, RegexQueryNrHits("\\wox"));
        AssertEquals(1, RegexQueryNrHits("493\\w32"));
        AssertEquals(1, RegexQueryNrHits("\\?\\?\\?"));
        AssertEquals(1, RegexQueryNrHits("\\?\\W\\?"));
        AssertEquals(1, RegexQueryNrHits("\\?\\S\\?"));
        AssertEquals(1, RegexQueryNrHits("\\[foo\\]"));
        AssertEquals(1, RegexQueryNrHits("\\[\\w{3}\\]"));
        // no matches because all whitespace stripped
        AssertEquals(0, RegexQueryNrHits("\\s.*"));
        // matches quick
        AssertEquals(1, RegexQueryNrHits("\\S*ck"));
        // matches 12.3
        AssertEquals(1, RegexQueryNrHits("[\\d\\.]{3,10}"));
        // matches 12.3
        AssertEquals(1, RegexQueryNrHits("\\d{1,3}(\\.(\\d{1,2}))+"));
        AssertEquals(1, RegexQueryNrHits("\\\\"));
        AssertEquals(1, RegexQueryNrHits("\\\\.*"));
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            RegexQueryNrHits("\\p");
        }));
        AssertTrue(expected.GetMessage().Contains("invalid character class"));
    }

    public virtual void TestCaseInsensitive()
    {
        AssertEquals(0, RegexQueryNrHits("Quick"));
        AssertEquals(1, CaseInsensitiveRegexQueryNrHits("Quick"));
    }

    public virtual void TestRegexNegatedCharacterClass()
    {
        AssertEquals(1, RegexQueryNrHits("[^a-z]"));
        AssertEquals(1, RegexQueryNrHits("[^03ad]"));
    }

    public virtual void TestCustomProvider()
    {
        AutomatonProvider myProvider = new AnonymousAutomatonProvider();
        RegexpQuery query = new RegexpQuery(NewTerm("<quickBrown>"), RegExp.ALL, myProvider, DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertEquals(1, searcher.Search(query, 5).totalHits.Value());
    }

    private sealed class AnonymousAutomatonProvider : AutomatonProvider
    {
        // automaton that matches quick or brown
        private Org.Apache.Lucene.Util.Automaton.Automaton quickBrownAutomaton = Operations.Union(Arrays.AsList(Automata.MakeString("quick"), Automata.MakeString("brown"), Automata.MakeString("bob")));
        public Org.Apache.Lucene.Util.Automaton.Automaton GetAutomaton(string name)
        {
            if (name.Equals("quickBrown"))
                return quickBrownAutomaton;
            else
                return null;
        }
    }

    /// <summary>
    /// Test a corner case for backtracking: In this case the term dictionary has 493432 followed by
    /// 49344. When backtracking from 49343... to 4934, it's necessary to test that 4934 itself is ok
    /// before trying to append more characters.
    /// </summary>
    public virtual void TestBacktracking()
    {
        AssertEquals(1, RegexQueryNrHits("4934[314]"));
    }

    /// <summary>
    /// Test worst-case for getCommonSuffix optimization
    /// </summary>
    public virtual void TestSlowCommonSuffix()
    {
        ExpectThrows(typeof(TooComplexToDeterminizeException), (() =>
        {
            new RegexpQuery(new Term("stringvalue", "(.*a){2000}"));
        }));
    }
}