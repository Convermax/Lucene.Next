using Lucene.Analysis;
using Lucene.Analysis.Standard;
using Lucene.Document;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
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

namespace Lucene.Queryparser.ComplexPhrase;
public class TestComplexPhraseQuery : LuceneTestCaseJupiter
{
    internal Lucene.Store.Directory rd;
    internal Analyzer analyzer;
    internal DocData[] docsContent = new[]
    {
        new DocData("john smith", "1", "developer"),
        new DocData("johathon smith", "2", "developer"),
        new DocData("john percival smith", "3", "designer"),
        new DocData("jackson waits tom", "4", "project manager"),
        new DocData("johny perkins", "5", "orders pizza"),
        new DocData("hapax neverson", "6", "never matches"),
        new DocData("dog cigar", "7", "just for synonyms"),
        new DocData("dogs don't smoke cigarettes", "8", "just for synonyms")
    };
    private IndexSearcher searcher;
    private IndexReader reader;
    internal string defaultFieldName = "name";
    internal bool inOrder = true;
    [Test]
    public virtual void TestComplexPhrases()
    {
        // Simple multi-term still works
        CheckMatches("\"john smith\"", "1");
        // wildcards and fuzzies are OK in
        CheckMatches("\"j*   smyth~\"", "1,2");
        // phrases
        // boolean logic works
        CheckMatches("\"(jo* -john)  smith\"", "2");
        // position logic works.
        CheckMatches("\"jo*  smith\"~2", "1,2,3");
        // range queries supported
        CheckMatches("\"jo* [sma TO smZ]\" ", "1,2");
        // Simple single-term still works
        CheckMatches("\"john\"", "1,3");
        // boolean logic with
        CheckMatches("\"(john OR johathon)  smith\"", "1,2");
        // brackets works.
        // boolean logic with
        CheckMatches("\"(john OR nosuchword*)  smith\"", "1");
        // brackets works when one of the terms in BooleanQuery does not exist (LUCENE-8305).
        // boolean logic with
        CheckMatches("\"(jo* -john) smyth~\"", "2");
        // brackets works.
        // checkMatches("\"john -percival\"", "1"); // not logic doesn't work
        // currently :(.
        // phrases with clauses producing
        CheckMatches("\"john  nosuchword*\"", "");
        // empty sets
        // mixing fields in a phrase is bad
        CheckBadQuery("\"jo*  id:1 smith\"");
        // phrases inside phrases is bad
        CheckBadQuery("\"jo* \"smith\" \"");
    }

    [Test]
    public virtual void TestSingleTermPhrase()
    {
        CheckMatches("\"joh*\"", "1,2,3,5");
        CheckMatches("\"joh~\"", "1,3,5");
        CheckMatches("\"joh*\" \"tom\"", "1,2,3,4,5");
        CheckMatches("+\"j*\" +\"tom\"", "4");
        CheckMatches("\"jo*\" \"[sma TO smZ]\" ", "1,2,3,5,8");
        CheckMatches("+\"j*hn\" +\"sm*h\"", "1,3");
    }

    [Test]
    public virtual void TestSynonyms()
    {
        CheckMatches("\"dogs\"", "8");
        MockSynonymAnalyzer synonym = new MockSynonymAnalyzer();
        CheckMatches("\"dogs\"", "7,8", synonym);
        // synonym is unidirectional
        CheckMatches("\"dog\"", "7", synonym);
        CheckMatches("\"dogs cigar*\"", "");
        CheckMatches("\"dog cigar*\"", "7");
        CheckMatches("\"dogs cigar*\"", "7", synonym);
        CheckMatches("\"dog cigar*\"", "7", synonym);
        CheckMatches("\"dogs cigar*\"~2", "7,8", synonym);
        // synonym is unidirectional
        CheckMatches("\"dog cigar*\"~2", "7", synonym);
    }

    [Test]
    public virtual void TestUnOrderedProximitySearches()
    {
        inOrder = true;
        // ordered proximity produces empty set
        CheckMatches("\"smith jo*\"~2", "");
        inOrder = false;
        // un-ordered proximity
        CheckMatches("\"smith jo*\"~2", "1,2,3");
    }

    private void CheckBadQuery(string qString)
    {
        ComplexPhraseQueryParser qp = new ComplexPhraseQueryParser(defaultFieldName, analyzer);
        qp.SetInOrder(inOrder);
        ExpectThrows<Exception>(typeof(Exception), (() =>
        {
            qp.Parse(qString);
        }));
    }

    private void CheckMatches(string qString, string expectedVals)
    {
        CheckMatches(qString, expectedVals, analyzer);
    }

    private void CheckMatches(string qString, string expectedVals, Analyzer anAnalyzer)
    {
        ComplexPhraseQueryParser qp = new ComplexPhraseQueryParser(defaultFieldName, anAnalyzer);
        qp.SetInOrder(inOrder);
        // usually a good idea
        qp.SetFuzzyPrefixLength(1);
        Query q = qp.Parse(qString);
        HashSet<string> expecteds = new HashSet<string>();
        string[] vals = expectedVals.Split(",");
        for (int i = 0; i < vals.Length; i++)
        {
            if (vals[i].Length > 0)
                expecteds.Add(vals[i]);
        }

        TopDocs td = searcher.Search(q, 10);
        ScoreDoc[] sd = td.scoreDocs;
        StoredFields storedFields = searcher.StoredFields();
        for (int i = 0; i < sd.Length; i++)
        {
            Lucene.Document.Document doc = storedFields.Document(sd[i].doc);
            string id = doc["id"];
            AssertTrue(qString + "matched doc#" + id + " not expected", expecteds.Contains(id));
            expecteds.Remove(id);
        }

        AssertEquals(qString + " missing some matches ", 0, expecteds.Count);
    }

    [Test]
    public virtual void TestFieldedQuery()
    {
        CheckMatches("name:\"john smith\"", "1");
        CheckMatches("name:\"j*   smyth~\"", "1,2");
        CheckMatches("role:\"developer\"", "1,2");
        CheckMatches("role:\"p* manager\"", "4");
        CheckMatches("role:de*", "1,2,3");
        CheckMatches("name:\"j* smyth~\"~5", "1,2,3");
        CheckMatches("role:\"p* manager\" AND name:jack*", "4");
        CheckMatches("+role:developer +name:jack*", "");
        CheckMatches("name:\"john smith\"~2 AND role:designer AND id:3", "3");
    }

    [Test]
    public virtual void TestToStringContainsSlop()
    {
        ComplexPhraseQueryParser qp = new ComplexPhraseQueryParser("", analyzer);
        int slop = Random().NextInt(31) + 1;
        string qString = "name:\"j* smyth~\"~" + slop;
        Query query = qp.Parse(qString);
        string actualQStr = query.ToString();
        AssertTrue("Slop is not shown in toString()", actualQStr.EndsWith("~" + slop));
        AssertEquals(qString, actualQStr);
        string @string = "\"j* smyth~\"";
        Query q = qp.Parse(@string);
        AssertEquals("Don't show implicit slop of zero", q.ToString(), @string);
    }

    [Test]
    public virtual void TestHashcodeEquals()
    {
        ComplexPhraseQueryParser qp = new ComplexPhraseQueryParser(defaultFieldName, analyzer);
        qp.SetInOrder(true);
        qp.SetFuzzyPrefixLength(1);
        string qString = "\"aaa* bbb*\"";
        Query q = qp.Parse(qString);
        Query q2 = qp.Parse(qString);
        AssertEquals(q.GetHashCode(), q2.GetHashCode());
        AssertEquals(q, q2);
        // SOLR-6011
        qp.SetInOrder(false);
        q2 = qp.Parse(qString);
        // although the general contract of hashCode can't guarantee different values, if we only change
        // one thing
        // about a single query, it normally should result in a different value (and will with the
        // current
        // implementation in ComplexPhraseQuery)
        AssertTrue(q.GetHashCode() != q2.GetHashCode());
        AssertTrue(!q.Equals(q2));
        AssertTrue(!q2.Equals(q));
    }

    [Test]
    public virtual void TestBoosts()
    {
        // top-level boosts should be preserved, interior boosts are ignored as they don't apply to
        // spans
        string topLevel = "(\"john^3 smit*\"~4)^2";
        ComplexPhraseQueryParser parser = new ComplexPhraseQueryParser("name", new StandardAnalyzer());
        parser.SetInOrder(true);
        Query actual = searcher.Rewrite(parser.Parse(topLevel));
        Query expected = new BoostQuery(new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term("name", "john")), new SpanTermQuery(new Term("name", "smith")) }, 4, true), 2);
        AssertEquals(expected, actual);
    }

    public override void SetUp()
    {
        base.SetUp();
        analyzer = new MockAnalyzer(Random());
        rd = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(rd, NewIndexWriterConfig(analyzer));
        for (int i = 0; i < docsContent.Length; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("name", docsContent[i].name, Field.Store.YES));
            doc.Add(NewTextField("id", docsContent[i].id, Field.Store.YES));
            doc.Add(NewTextField("role", docsContent[i].role, Field.Store.YES));
            w.AddDocument(doc);
        }

        w.Dispose();
        reader = DirectoryReader.Open(rd);
        searcher = NewSearcher(reader);
    }


    public override void TearDown()
    {
        base.TearDown();
        IOUtils.Dispose(reader, rd);
    }

    internal class DocData
    {
        internal string name;
        internal string id;
        internal string role;
        public DocData(string name, string id, string role) : base()
        {
            this.name = name;
            this.id = id;
            this.role = role;
        }
    }
}