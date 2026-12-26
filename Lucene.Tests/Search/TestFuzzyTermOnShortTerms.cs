using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestFuzzyTermOnShortTerms : LuceneTestCase
{
    private static readonly string FieldName = "field";
    public virtual void Test()
    {
        // proves rule that edit distance between the two terms
        // must be > smaller term for there to be a match
        Analyzer a = GetAnalyzer();
        // these work
        CountHits(a, new string[] { "abc" }, new FuzzyQuery(new Term(FieldName, "ab"), 1), 1);
        CountHits(a, new string[] { "ab" }, new FuzzyQuery(new Term(FieldName, "abc"), 1), 1);
        CountHits(a, new string[] { "abcde" }, new FuzzyQuery(new Term(FieldName, "abc"), 2), 1);
        CountHits(a, new string[] { "abc" }, new FuzzyQuery(new Term(FieldName, "abcde"), 2), 1);
        CountHits(a, new string[] { "ab" }, new FuzzyQuery(new Term(FieldName, "a"), 1), 1);
        CountHits(a, new string[] { "a" }, new FuzzyQuery(new Term(FieldName, "ab"), 1), 1);
        CountHits(a, new string[] { "abc" }, new FuzzyQuery(new Term(FieldName, "a"), 2), 1);
        CountHits(a, new string[] { "a" }, new FuzzyQuery(new Term(FieldName, "abc"), 2), 1);
        CountHits(a, new string[] { "abcd" }, new FuzzyQuery(new Term(FieldName, "ab"), 2), 1);
        CountHits(a, new string[] { "ab" }, new FuzzyQuery(new Term(FieldName, "abcd"), 2), 1);
    }

    private void CountHits(Analyzer analyzer, string[] docs, Query q, int expected)
    {
        Directory d = GetDirectory(analyzer, docs);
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
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Simple, true);
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    public static Directory GetDirectory(Analyzer analyzer, string[] vals)
    {
        Directory directory = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = TestUtil.NextInt(Random(), 100, 1000);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, iwc);
        foreach (string s in vals)
        {
            Document d = new Document();
            d.Add(NewTextField(FieldName, s, Field.Store.Yes));
            writer.AddDocument(d);
        }

        writer.Dispose();
        return directory;
    }
}
