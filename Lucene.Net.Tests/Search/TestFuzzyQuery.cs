using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
public class TestFuzzyQuery : LuceneTestCase
{
    public virtual void TestBasicPrefix()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        AddDoc("abc", writer);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        writer.Dispose();
        FuzzyQuery query = new FuzzyQuery(new Term("field", "abc"), FuzzyQuery.defaultMaxEdits, 1);
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestFuzziness()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewMergePolicy(Random(), false)));
        AddDoc("aaaaa", writer);
        AddDoc("aaaab", writer);
        AddDoc("aaabb", writer);
        AddDoc("aabbb", writer);
        AddDoc("abbbb", writer);
        AddDoc("bbbbb", writer);
        AddDoc("ddddd", writer);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        writer.Dispose();
        FuzzyQuery query = new FuzzyQuery(new Term("field", "aaaaa"), FuzzyQuery.defaultMaxEdits, 0);
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        // same with prefix
        query = new FuzzyQuery(new Term("field", "aaaaa"), FuzzyQuery.defaultMaxEdits, 1);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        query = new FuzzyQuery(new Term("field", "aaaaa"), FuzzyQuery.defaultMaxEdits, 2);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        query = new FuzzyQuery(new Term("field", "aaaaa"), FuzzyQuery.defaultMaxEdits, 3);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        query = new FuzzyQuery(new Term("field", "aaaaa"), FuzzyQuery.defaultMaxEdits, 4);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(2, hits.Length);
        query = new FuzzyQuery(new Term("field", "aaaaa"), FuzzyQuery.defaultMaxEdits, 5);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        query = new FuzzyQuery(new Term("field", "aaaaa"), FuzzyQuery.defaultMaxEdits, 6);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        // test scoring
        query = new FuzzyQuery(new Term("field", "bbbbb"), FuzzyQuery.defaultMaxEdits, 0);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("3 documents should match", 3, hits.Length);
        IList<string> order = DummyArrays.AsList("bbbbb", "abbbb", "aabbb");
        StoredFields storedFields = searcher.StoredFields();
        for (int i = 0; i < hits.Length; i++)
        {
            string term = storedFields.Document(hits[i].doc)["field"];
            // System.out.println(hits[i].score);
            AssertEquals(order[i], term);
        }

        // test pq size by supplying maxExpansions=2
        // This query would normally return 3 documents, because 3 terms match (see above):
        query = new FuzzyQuery(new Term("field", "bbbbb"), FuzzyQuery.defaultMaxEdits, 0, 2, false);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("only 2 documents should match", 2, hits.Length);
        order = DummyArrays.AsList("bbbbb", "abbbb");
        for (int i = 0; i < hits.Length; i++)
        {
            string term = storedFields.Document(hits[i].doc)["field"];
            // System.out.println(hits[i].score);
            AssertEquals(order[i], term);
        }

        // not similar enough:
        query = new FuzzyQuery(new Term("field", "xxxxx"), FuzzyQuery.defaultMaxEdits, 0);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        query = new FuzzyQuery(new Term("field", "aaccc"), FuzzyQuery.defaultMaxEdits, 0); // edit distance to "aaaaa" = 3
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        // query identical to a word in the index:
        query = new FuzzyQuery(new Term("field", "aaaaa"), FuzzyQuery.defaultMaxEdits, 0);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        AssertEquals(storedFields.Document(hits[0].doc)["field"], ("aaaaa"));
        // default allows for up to two edits:
        AssertEquals(storedFields.Document(hits[1].doc)["field"], ("aaaab"));
        AssertEquals(storedFields.Document(hits[2].doc)["field"], ("aaabb"));
        // query similar to a word in the index:
        query = new FuzzyQuery(new Term("field", "aaaac"), FuzzyQuery.defaultMaxEdits, 0);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        AssertEquals(storedFields.Document(hits[0].doc)["field"], ("aaaaa"));
        AssertEquals(storedFields.Document(hits[1].doc)["field"], ("aaaab"));
        AssertEquals(storedFields.Document(hits[2].doc)["field"], ("aaabb"));
        // now with prefix
        query = new FuzzyQuery(new Term("field", "aaaac"), FuzzyQuery.defaultMaxEdits, 1);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        AssertEquals(storedFields.Document(hits[0].doc)["field"], ("aaaaa"));
        AssertEquals(storedFields.Document(hits[1].doc)["field"], ("aaaab"));
        AssertEquals(storedFields.Document(hits[2].doc)["field"], ("aaabb"));
        query = new FuzzyQuery(new Term("field", "aaaac"), FuzzyQuery.defaultMaxEdits, 2);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        AssertEquals(storedFields.Document(hits[0].doc)["field"], ("aaaaa"));
        AssertEquals(storedFields.Document(hits[1].doc)["field"], ("aaaab"));
        AssertEquals(storedFields.Document(hits[2].doc)["field"], ("aaabb"));
        query = new FuzzyQuery(new Term("field", "aaaac"), FuzzyQuery.defaultMaxEdits, 3);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        AssertEquals(storedFields.Document(hits[0].doc)["field"], ("aaaaa"));
        AssertEquals(storedFields.Document(hits[1].doc)["field"], ("aaaab"));
        AssertEquals(storedFields.Document(hits[2].doc)["field"], ("aaabb"));
        query = new FuzzyQuery(new Term("field", "aaaac"), FuzzyQuery.defaultMaxEdits, 4);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(2, hits.Length);
        AssertEquals(storedFields.Document(hits[0].doc)["field"], ("aaaaa"));
        AssertEquals(storedFields.Document(hits[1].doc)["field"], ("aaaab"));
        query = new FuzzyQuery(new Term("field", "aaaac"), FuzzyQuery.defaultMaxEdits, 5);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        query = new FuzzyQuery(new Term("field", "ddddX"), FuzzyQuery.defaultMaxEdits, 0);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        AssertEquals(storedFields.Document(hits[0].doc)["field"], ("ddddd"));
        // now with prefix
        query = new FuzzyQuery(new Term("field", "ddddX"), FuzzyQuery.defaultMaxEdits, 1);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        AssertEquals(storedFields.Document(hits[0].doc)["field"], ("ddddd"));
        query = new FuzzyQuery(new Term("field", "ddddX"), FuzzyQuery.defaultMaxEdits, 2);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        AssertEquals(storedFields.Document(hits[0].doc)["field"], ("ddddd"));
        query = new FuzzyQuery(new Term("field", "ddddX"), FuzzyQuery.defaultMaxEdits, 3);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        AssertEquals(storedFields.Document(hits[0].doc)["field"], ("ddddd"));
        query = new FuzzyQuery(new Term("field", "ddddX"), FuzzyQuery.defaultMaxEdits, 4);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        AssertEquals(storedFields.Document(hits[0].doc)["field"], ("ddddd"));
        query = new FuzzyQuery(new Term("field", "ddddX"), FuzzyQuery.defaultMaxEdits, 5);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        // different field = no match:
        query = new FuzzyQuery(new Term("anotherfield", "ddddX"), FuzzyQuery.defaultMaxEdits, 0);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(0, hits.Length);
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestPrefixLengthEqualStringLength()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        AddDoc("b*a", writer);
        AddDoc("b*ab", writer);
        AddDoc("b*abc", writer);
        AddDoc("b*abcd", writer);
        string multibyte = "아프리카코끼리속";
        AddDoc(multibyte, writer);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        writer.Dispose();
        int maxEdits = 0;
        int prefixLength = 3;
        FuzzyQuery query = new FuzzyQuery(new Term("field", "b*a"), maxEdits, prefixLength);
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        maxEdits = 1;
        query = new FuzzyQuery(new Term("field", "b*a"), maxEdits, prefixLength);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(2, hits.Length);
        maxEdits = 2;
        query = new FuzzyQuery(new Term("field", "b*a"), maxEdits, prefixLength);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        maxEdits = 1;
        prefixLength = multibyte.Length() - 1;
        query = new FuzzyQuery(new Term("field", multibyte.Substring(0, prefixLength)), maxEdits, prefixLength);
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(1, hits.Length);
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void Test2()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, new MockAnalyzer(Random(), MockTokenizer.KEYWORD, false));
        AddDoc("LANGE", writer);
        AddDoc("LUETH", writer);
        AddDoc("PIRSING", writer);
        AddDoc("RIEGEL", writer);
        AddDoc("TRZECZIAK", writer);
        AddDoc("WALKER", writer);
        AddDoc("WBR", writer);
        AddDoc("WE", writer);
        AddDoc("WEB", writer);
        AddDoc("WEBE", writer);
        AddDoc("WEBER", writer);
        AddDoc("WEBERE", writer);
        AddDoc("WEBREE", writer);
        AddDoc("WEBEREI", writer);
        AddDoc("WBRE", writer);
        AddDoc("WITTKOPF", writer);
        AddDoc("WOJNAROWSKI", writer);
        AddDoc("WRICKE", writer);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        writer.Dispose();
        FuzzyQuery query = new FuzzyQuery(new Term("field", "WEBER"), 2, 1);
        // query.setRewriteMethod(FuzzyQuery.SCORING_BOOLEAN_QUERY_REWRITE);
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(8, hits.Length);
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSingleQueryExactMatchScoresHighest()
    {
        // See issue LUCENE-329 - IDF shouldn't wreck similarity ranking
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        AddDoc("smith", writer);
        AddDoc("smith", writer);
        AddDoc("smith", writer);
        AddDoc("smith", writer);
        AddDoc("smith", writer);
        AddDoc("smith", writer);
        AddDoc("smythe", writer);
        AddDoc("smdssasd", writer);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new ClassicSimilarity()); // avoid randomisation of similarity algo by test framework
        writer.Dispose();
        string[] searchTerms = new[]
        {
            "smith",
            "smythe",
            "smdssasd"
        };
        StoredFields storedFields = reader.StoredFields();
        foreach (string searchTerm in searchTerms)
        {
            FuzzyQuery query = new FuzzyQuery(new Term("field", searchTerm), 2, 1);
            ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
            Org.Apache.Lucene.Document.Document bestDoc = storedFields.Document(hits[0].doc);
            AssertTrue(hits.Length > 0);
            string topMatch = bestDoc["field"];
            AssertEquals(searchTerm, topMatch);
            if (hits.Length > 1)
            {
                Org.Apache.Lucene.Document.Document worstDoc = storedFields.Document(hits[hits.Length - 1].doc);
                string worstMatch = worstDoc["field"];
                AssertNotSame(searchTerm, worstMatch);
            }
        }

        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestMultipleQueriesIdfWorks()
    {
        // With issue LUCENE-329 - it could be argued a
        // MultiTermQuery.TopTermsBoostOnlyBooleanQueryRewrite
        // is the solution as it disables IDF.
        // However - IDF is still useful as in this case where there are multiple FuzzyQueries.
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        AddDoc("michael smith", writer);
        AddDoc("michael lucero", writer);
        AddDoc("doug cutting", writer);
        AddDoc("doug cuttin", writer);
        AddDoc("michael wardle", writer);
        AddDoc("micheal vegas", writer);
        AddDoc("michael lydon", writer);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        searcher.SetSimilarity(new ClassicSimilarity()); // avoid randomisation of similarity algo by test framework
        writer.Dispose();
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        string commonSearchTerm = "michael";
        FuzzyQuery commonQuery = new FuzzyQuery(new Term("field", commonSearchTerm), 2, 1);
        query.Add(commonQuery, Occur.SHOULD);
        string rareSearchTerm = "cutting";
        FuzzyQuery rareQuery = new FuzzyQuery(new Term("field", rareSearchTerm), 2, 1);
        query.Add(rareQuery, Occur.SHOULD);
        ScoreDoc[] hits = searcher.Search(query.Build(), 1000).scoreDocs;
        // Matches on the rare surname should be worth more than matches on the common forename
        AssertEquals(7, hits.Length);
        Org.Apache.Lucene.Document.Document bestDoc = searcher.StoredFields().Document(hits[0].doc);
        string topMatch = bestDoc["field"];
        AssertTrue(topMatch.Contains(rareSearchTerm));
        Org.Apache.Lucene.Document.Document runnerUpDoc = searcher.StoredFields().Document(hits[1].doc);
        string runnerUpMatch = runnerUpDoc["field"];
        AssertTrue(runnerUpMatch.Contains("cuttin"));
        Org.Apache.Lucene.Document.Document worstDoc = searcher.StoredFields().Document(hits[hits.Length - 1].doc);
        string worstMatch = worstDoc["field"];
        // misspelling of common name
        AssertTrue(worstMatch.Contains("micheal"));
        reader.Dispose();
        directory.Dispose();
    }

    /// <summary>
    /// MultiTermQuery provides (via attribute) information about which values must be competitive to
    /// enter the priority queue.
    /// 
    /// <p>FuzzyQuery optimizes itself around this information, if the attribute is not implemented
    /// correctly, there will be problems!
    /// </summary>
    public virtual void TestTieBreaker()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        AddDoc("a123456", writer);
        AddDoc("c123456", writer);
        AddDoc("d123456", writer);
        AddDoc("e123456", writer);
        Org.Apache.Lucene.Store.Directory directory2 = NewDirectory();
        RandomIndexWriter writer2 = new RandomIndexWriter(Random(), directory2);
        AddDoc("a123456", writer2);
        AddDoc("b123456", writer2);
        AddDoc("b123456", writer2);
        AddDoc("b123456", writer2);
        AddDoc("c123456", writer2);
        AddDoc("f123456", writer2);
        IndexReader ir1 = writer.GetReader();
        IndexReader ir2 = writer2.GetReader();
        MultiReader mr = new MultiReader(ir1, ir2);
        IndexSearcher searcher = NewSearcher(mr);
        FuzzyQuery fq = new FuzzyQuery(new Term("field", "z123456"), 1, 0, 2, false);
        TopDocs docs = searcher.Search(fq, 2);
        // 5 docs, from the a and b's
        AssertEquals(5, docs.totalHits.Value());
        mr.Dispose();
        ir1.Dispose();
        ir2.Dispose();
        writer.Dispose();
        writer2.Dispose();
        directory.Dispose();
        directory2.Dispose();
    }

    /// <summary>
    /// Test the TopTermsBoostOnlyBooleanQueryRewrite rewrite method.
    /// </summary>
    public virtual void TestBoostOnlyRewrite()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        AddDoc("Lucene", writer);
        AddDoc("Lucene", writer);
        AddDoc("Lucenne", writer);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        writer.Dispose();
        FuzzyQuery query = new FuzzyQuery(new Term("field", "lucene"), FuzzyQuery.defaultMaxEdits, FuzzyQuery.defaultPrefixLength, FuzzyQuery.defaultMaxExpansions, FuzzyQuery.defaultTranspositions, new MultiTermQuery.TopTermsBoostOnlyBooleanQueryRewrite(50));
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals(3, hits.Length);
        // normally, 'Lucenne' would be the first result as IDF will skew the score.
        AssertEquals("Lucene", reader.StoredFields().Document(hits[0].doc)["field"]);
        AssertEquals("Lucene", reader.StoredFields().Document(hits[1].doc)["field"]);
        AssertEquals("Lucenne", reader.StoredFields().Document(hits[2].doc)["field"]);
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestGiga()
    {
        Org.Apache.Lucene.Store.Directory index = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), index);
        AddDoc("Lucene in Action", w);
        AddDoc("Lucene for Dummies", w);
        // addDoc("Giga", w);
        AddDoc("Giga byte", w);
        AddDoc("ManagingGigabytesManagingGigabyte", w);
        AddDoc("ManagingGigabytesManagingGigabytes", w);
        AddDoc("The Art of Computer Science", w);
        AddDoc("J. K. Rowling", w);
        AddDoc("JK Rowling", w);
        AddDoc("Joanne K Roling", w);
        AddDoc("Bruce Willis", w);
        AddDoc("Willis bruce", w);
        AddDoc("Brute willis", w);
        AddDoc("B. willis", w);
        IndexReader r = w.GetReader();
        w.Dispose();
        Query q = new FuzzyQuery(new Term("field", "giga"), 0);
        // 3. search
        IndexSearcher searcher = NewSearcher(r);
        ScoreDoc[] hits = searcher.Search(q, 10).scoreDocs;
        AssertEquals(1, hits.Length);
        AssertEquals("Giga byte", searcher.StoredFields().Document(hits[0].doc)["field"]);
        r.Dispose();
        w.Dispose();
        index.Dispose();
    }

    public virtual void TestDistanceAsEditsSearching()
    {
        Org.Apache.Lucene.Store.Directory index = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), index);
        AddDoc("foobar", w);
        AddDoc("test", w);
        AddDoc("working", w);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        w.Dispose();
        FuzzyQuery q = new FuzzyQuery(new Term("field", "fouba"), 2);
        ScoreDoc[] hits = searcher.Search(q, 10).scoreDocs;
        AssertEquals(1, hits.Length);
        AssertEquals("foobar", searcher.StoredFields().Document(hits[0].doc)["field"]);
        q = new FuzzyQuery(new Term("field", "foubara"), 2);
        hits = searcher.Search(q, 10).scoreDocs;
        AssertEquals(1, hits.Length);
        AssertEquals("foobar", searcher.StoredFields().Document(hits[0].doc)["field"]);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new FuzzyQuery(new Term("field", "t"), 3);
        }));
        reader.Dispose();
        index.Dispose();
    }

    public virtual void TestValidation()
    {
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new FuzzyQuery(new Term("field", "foo"), -1, 0, 1, false);
        }));
        AssertTrue(expected.GetMessage().Contains("maxEdits"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new FuzzyQuery(new Term("field", "foo"), LevenshteinAutomata.MAXIMUM_SUPPORTED_DISTANCE + 1, 0, 1, false);
        }));
        AssertTrue(expected.GetMessage().Contains("maxEdits must be between"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new FuzzyQuery(new Term("field", "foo"), 1, -1, 1, false);
        }));
        AssertTrue(expected.GetMessage().Contains("prefixLength cannot be negative"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new FuzzyQuery(new Term("field", "foo"), 1, 0, -1, false);
        }));
        AssertTrue(expected.GetMessage().Contains("maxExpansions must be positive"));
        expected = ExpectThrows(typeof(ArgumentException), (() =>
        {
            new FuzzyQuery(new Term("field", "foo"), 1, 0, -1, false);
        }));
        AssertTrue(expected.GetMessage().Contains("maxExpansions must be positive"));
    }

    private void AddDoc(string text, RandomIndexWriter writer)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", text, Field.Store.YES));
        writer.AddDocument(doc);
    }

    private string RandomSimpleString(int digits)
    {
        int termLength = TestUtil.NextInt(Random(), 1, 8);
        char[] chars = new char[termLength];
        for (int i = 0; i < termLength; i++)
        {
            chars[i] = (char)(('a' + Random().NextInt(digits)));
        }

        return new string (chars);
    }

    public virtual void TestRandom()
    {
        int digits = TestUtil.NextInt(Random(), 2, 3);
        // underestimated total number of unique terms that randomSimpleString
        // maybe generate, it assumes all terms have a length of 7
        int vocabularySize = digits << 7;
        int numTerms = Math.Min(AtLeast(100), vocabularySize);
        HashSet<string> terms = new HashSet();
        while (terms.Count < numTerms)
        {
            terms.Add(RandomSimpleString(digits));
        }

        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        foreach (string term in terms)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("field", term, Field.Store.YES));
            w.AddDocument(doc);
        }

        Org.Apache.Lucene.Index.DirectoryReader r = w.GetReader();
        w.Dispose();
        // System.out.println("TEST: reader=" + r);
        IndexSearcher s = NewSearcher(r);
        int iters = AtLeast(200);
        for (int iter = 0; iter < iters; iter++)
        {
            string queryTerm = RandomSimpleString(digits);
            int prefixLength = Random().NextInt(queryTerm.Length());
            string queryPrefix = queryTerm.Substring(0, prefixLength);
            // we don't look at scores here:
            IList<TermAndScore>[] expected = new IList[3];
            for (int ed = 0; ed < 3; ed++)
            {
                expected[ed] = new List<TermAndScore>();
            }

            foreach (string term in terms)
            {
                if (term.StartsWith(queryPrefix) == false)
                {
                    continue;
                }

                int ed = GetDistance(term, queryTerm);
                float score = 1F - (float)(ed) / (float)(Math.Min(queryTerm.Length(), term.Length()));
                while (ed < 3)
                {
                    expected[ed].Add(new TermAndScore(term, score));
                    ed++;
                }
            }

            for (int ed = 0; ed < 3; ed++)
            {
                Collections.Sort(expected[ed]);
                int queueSize = TestUtil.NextInt(Random(), 1, terms.Count);
                /*
                 System.out.println("\nTEST: query=" + queryTerm + " ed=" + ed + " queueSize=" + queueSize + " vs expected match size=" + expected[ed].size() + " prefixLength=" + prefixLength);
                 for(TermAndScore ent : expected[ed]) {
                 System.out.println("  " + ent);
                 }
                 */
                FuzzyQuery query = new FuzzyQuery(new Term("field", queryTerm), ed, prefixLength, queueSize, true);
                TopDocs hits = s.Search(query, terms.Count);
                HashSet<string> actual = new HashSet();
                StoredFields storedFields = s.StoredFields();
                foreach (ScoreDoc hit in hits.scoreDocs)
                {
                    Org.Apache.Lucene.Document.Document doc = storedFields.Document(hit.doc);
                    actual.Add(doc["field"]); // System.out.println("   actual: " + doc.get("field") + " score=" + hit.score);
                }

                HashSet<string> expectedTop = new HashSet();
                int limit = Math.Min(queueSize, expected[ed].Count);
                for (int i = 0; i < limit; i++)
                {
                    expectedTop.Add(expected[ed][i].term);
                }

                if (actual.Equals(expectedTop) == false)
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("FAILED: query=" + queryTerm + " ed=" + ed + " queueSize=" + queueSize + " vs expected match size=" + expected[ed].Count + " prefixLength=" + prefixLength + "\n");
                    bool first = true;
                    foreach (string term in actual)
                    {
                        if (expectedTop.Contains(term) == false)
                        {
                            if (first)
                            {
                                sb.Append("  these matched but shouldn't:\n");
                                first = false;
                            }

                            sb.Append("    " + term + "\n");
                        }
                    }

                    first = true;
                    foreach (string term in expectedTop)
                    {
                        if (actual.Contains(term) == false)
                        {
                            if (first)
                            {
                                sb.Append("  these did not match but should:\n");
                                first = false;
                            }

                            sb.Append("    " + term + "\n");
                        }
                    }

                    throw new InvalidOperationException(sb.ToString());
                }
            }
        }

        IOUtils.Dispose(r, dir);
    }

    private record TermAndScore(string term, float score) : IComparable<TermAndScore>
    {
        public virtual int CompareTo(TermAndScore other)
        {
            // higher score sorts first, and if scores are tied, lower term sorts first
            if (score > other.score)
            {
                return -1;
            }
            else if (score < other.score)
            {
                return 1;
            }
            else
            {
                return term.CompareTo(other.term);
            }
        }
    }

    // Poached from LuceneLevenshteinDistance.java (from suggest module): it supports transpositions
    // (treats them as ed=1, not ed=2)
    private static int GetDistance(string target, string other)
    {
        IntsRef targetPoints;
        IntsRef otherPoints;
        int n;
        // cost array
        int[][] d;
        // NOTE: if we cared, we could 3*m space instead of m*n space, similar to
        // what LevenshteinDistance does, except cycling thru a ring of three
        // horizontal cost arrays... but this comparator is never actually used by
        // DirectSpellChecker, it's only used for merging results from multiple shards
        // in "distributed spellcheck", and it's inefficient in other ways too...
        // cheaper to do this up front once
        targetPoints = ToIntsRef(target);
        otherPoints = ToIntsRef(other);
        n = targetPoints.length;
        int m = otherPoints.length;
        d = new int[n + 1][m + 1];
        if (n == 0 || m == 0)
        {
            if (n == m)
            {
                return 0;
            }
            else
            {
                return Math.Max(n, m);
            }
        }

        // indexes into strings s and t
        // iterates through s
        int i;
        // iterates through t
        int j;
        // jth character of t
        int t_j;
        // cost
        int cost;
        for (i = 0; i <= n; i++)
        {
            d[i][0] = i;
        }

        for (j = 0; j <= m; j++)
        {
            d[0][j] = j;
        }

        for (j = 1; j <= m; j++)
        {
            t_j = otherPoints.ints[j - 1];
            for (i = 1; i <= n; i++)
            {
                cost = targetPoints.ints[i - 1] == t_j ? 0 : 1;
                // minimum of cell to the left+1, to the top+1, diagonally left and up +cost
                d[i][j] = Math.Min(Math.Min(d[i - 1][j] + 1, d[i][j - 1] + 1), d[i - 1][j - 1] + cost);
                // transposition
                if (i > 1 && j > 1 && targetPoints.ints[i - 1] == otherPoints.ints[j - 2] && targetPoints.ints[i - 2] == otherPoints.ints[j - 1])
                {
                    d[i][j] = Math.Min(d[i][j], d[i - 2][j - 2] + cost);
                }
            }
        }

        return d[n][m];
    }

    private static IntsRef ToIntsRef(string s)
    {
        // worst case
        IntsRef @ref = new IntsRef(s.Length());
        int utf16Len = s.Length();
        for (int i = 0, cp = 0; i < utf16Len; i += Character.CharCount(cp))
        {
            cp = @ref.ints[@ref.length++] = Character.CodePointAt(s, i);
        }

        return @ref;
    }

    public virtual void TestVisitor()
    {
        FuzzyQuery q = new FuzzyQuery(new Term("field", "blob"), 2);
        AtomicBoolean visited = new AtomicBoolean(false);
        q.Visit(new AnonymousQueryVisitor());
        AssertTrue(visited.Get());
    }

    private sealed class AnonymousQueryVisitor : QueryVisitor
    {
        public override void ConsumeTermsMatching(Query query, string field, Func<ByteRunAutomaton> automaton)
        {
            visited.Set(true);
            ByteRunAutomaton a = automaton.Get();
            AssertMatches(a, "blob");
            AssertMatches(a, "bolb");
            AssertMatches(a, "blobby");
            AssertNoMatches(a, "bolbby");
        }
    }

    private static void AssertMatches(ByteRunAutomaton automaton, string text)
    {
        BytesRef b = NewBytesRef(text);
        AssertTrue(automaton.Run(b.bytes, b.offset, b.length));
    }

    private static void AssertNoMatches(ByteRunAutomaton automaton, string text)
    {
        BytesRef b = NewBytesRef(text);
        AssertFalse(automaton.Run(b.bytes, b.offset, b.length));
    }
}