using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestFuzzyTermOnShortTerms : LuceneTestCase
{
    private static readonly string FIELD = "field";
    public virtual void Test()
    {
        // proves rule that edit distance between the two terms
        // must be > smaller term for there to be a match
        Analyzer a = GetAnalyzer();
        // these work
        CountHits(a, new string[] { "abc" }, new FuzzyQuery(new Term(FIELD, "ab"), 1), 1);
        CountHits(a, new string[] { "ab" }, new FuzzyQuery(new Term(FIELD, "abc"), 1), 1);
        CountHits(a, new string[] { "abcde" }, new FuzzyQuery(new Term(FIELD, "abc"), 2), 1);
        CountHits(a, new string[] { "abc" }, new FuzzyQuery(new Term(FIELD, "abcde"), 2), 1);
        CountHits(a, new string[] { "ab" }, new FuzzyQuery(new Term(FIELD, "a"), 1), 1);
        CountHits(a, new string[] { "a" }, new FuzzyQuery(new Term(FIELD, "ab"), 1), 1);
        CountHits(a, new string[] { "abc" }, new FuzzyQuery(new Term(FIELD, "a"), 2), 1);
        CountHits(a, new string[] { "a" }, new FuzzyQuery(new Term(FIELD, "abc"), 2), 1);
        CountHits(a, new string[] { "abcd" }, new FuzzyQuery(new Term(FIELD, "ab"), 2), 1);
        CountHits(a, new string[] { "ab" }, new FuzzyQuery(new Term(FIELD, "abcd"), 2), 1);
    }

    private void CountHits(Analyzer analyzer, string[] docs, Query q, int expected)
    {
        Lucene.Store.Directory d = GetDirectory(analyzer, docs);
        IndexReader r = DirectoryReader.Open(d);
        IndexSearcher s = new IndexSearcher(r);
        int totalHits = s.Count(q);
        AssertEquals(q.ToString(), expected, totalHits);
        r.Dispose();
        d.Dispose();
    }

    public static Analyzer GetAnalyzer()
    {
        return new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    public static Lucene.Store.Directory GetDirectory(Analyzer analyzer, string[] vals)
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 100, 1000)).SetMergePolicy(NewLogMergePolicy()));
        foreach (string s in vals)
        {
            Lucene.Documents.Document d = new Lucene.Documents.Document();
            d.Add(NewTextField(FIELD, s, Field.Store.YES));
            writer.AddDocument(d);
        }

        writer.Dispose();
        return directory;
    }
}
