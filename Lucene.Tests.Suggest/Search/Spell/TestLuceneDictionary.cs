using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Spell;

/// <summary>
/// Test case for LuceneDictionary. It first creates a simple index and then a couple of instances of
/// LuceneDictionary on different fields and checks if all the right text comes back.
/// </summary>
public class TestLuceneDictionary : LuceneTestCase
{
    private Directory store;
    private Analyzer analyzer;
    private IndexReader indexReader = null;
    private LuceneDictionary ld;
    private IBytesRefIterator it;
    private BytesRef spare = new BytesRef();

    public override void SetUp()
    {
        base.SetUp();
        store = NewDirectory();
        analyzer = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        IndexWriter writer = new IndexWriter(store, NewIndexWriterConfig(analyzer));

        Document doc;

        doc = new Document();
        doc.Add(NewTextField("aaa", "foo", Field.Store.Yes));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(NewTextField("aaa", "foo", Field.Store.Yes));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(NewTextField("contents", "Tom", Field.Store.Yes));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(NewTextField("contents", "Jerry", Field.Store.Yes));
        writer.AddDocument(doc);

        doc = new Document();
        doc.Add(NewTextField("zzz", "bar", Field.Store.Yes));
        writer.AddDocument(doc);

        writer.ForceMerge(1);
        writer.Dispose();
    }

    public override void TearDown()
    {
        if (indexReader != null)
        {
            indexReader.Dispose();
        }

        store.Dispose();
        analyzer.Dispose();
        base.TearDown();
    }

    public virtual void TestFieldNonExistent()
    {
        try
        {
            indexReader = DirectoryReader.Open(store);

            ld = new LuceneDictionary(indexReader, "nonexistent_field");
            it = ld.GetEntryIterator();

            AssertNull("More elements than expected", spare = it.Next());
        }
        finally
        {
            if (indexReader != null)
            {
                indexReader.Dispose();
            }
        }
    }

    public virtual void TestFieldAaa()
    {
        try
        {
            indexReader = DirectoryReader.Open(store);

            ld = new LuceneDictionary(indexReader, "aaa");
            it = ld.GetEntryIterator();
            AssertNotNull("First element doesn't exist.", spare = it.Next());
            AssertTrue("First element isn't correct", spare.Utf8ToString().Equals("foo"));
            AssertNull("More elements than expected", it.Next());
        }
        finally
        {
            if (indexReader != null)
            {
                indexReader.Dispose();
            }
        }
    }

    public virtual void TestFieldContents_1()
    {
        try
        {
            indexReader = DirectoryReader.Open(store);

            ld = new LuceneDictionary(indexReader, "contents");
            it = ld.GetEntryIterator();

            AssertNotNull("First element doesn't exist.", spare = it.Next());
            AssertTrue("First element isn't correct", spare.Utf8ToString().Equals("Jerry"));
            AssertNotNull("Second element doesn't exist.", spare = it.Next());
            AssertTrue("Second element isn't correct", spare.Utf8ToString().Equals("Tom"));
            AssertNull("More elements than expected", it.Next());

            ld = new LuceneDictionary(indexReader, "contents");
            it = ld.GetEntryIterator();

            int counter = 2;
            while (it.Next() != null)
            {
                counter--;
            }

            AssertTrue("Number of words incorrect", counter == 0);
        }
        finally
        {
            if (indexReader != null)
            {
                indexReader.Dispose();
            }
        }
    }

    public virtual void TestFieldContents_2()
    {
        try
        {
            indexReader = DirectoryReader.Open(store);

            ld = new LuceneDictionary(indexReader, "contents");
            it = ld.GetEntryIterator();

            // just iterate through words
            AssertEquals("First element isn't correct", "Jerry", it.Next().Utf8ToString());
            AssertEquals("Second element isn't correct", "Tom", it.Next().Utf8ToString());
            AssertNull("Nonexistent element is really null", it.Next());
        }
        finally
        {
            if (indexReader != null)
            {
                indexReader.Dispose();
            }
        }
    }

    public virtual void TestFieldZzz()
    {
        try
        {
            indexReader = DirectoryReader.Open(store);

            ld = new LuceneDictionary(indexReader, "zzz");
            it = ld.GetEntryIterator();

            AssertNotNull("First element doesn't exist.", spare = it.Next());
            AssertEquals("First element isn't correct", "bar", spare.Utf8ToString());
            AssertNull("More elements than expected", it.Next());
        }
        finally
        {
            if (indexReader != null)
            {
                indexReader.Dispose();
            }
        }
    }

    public virtual void TestSpellchecker()
    {
        Directory dir = NewDirectory();
        SpellChecker sc = new SpellChecker(dir);
        indexReader = DirectoryReader.Open(store);
        sc.IndexDictionary(new LuceneDictionary(indexReader, "contents"), NewIndexWriterConfig(), false);
        string[] suggestions = sc.SuggestSimilar("", 1);
        AssertEquals(0, suggestions.Length);
        suggestions = sc.SuggestSimilar("Tam", 1);
        AssertEquals(1, suggestions.Length);
        AssertEquals("Tom", suggestions[0]);
        suggestions = sc.SuggestSimilar("Jarry", 1);
        AssertEquals(1, suggestions.Length);
        AssertEquals("Jerry", suggestions[0]);
        indexReader.Dispose();
        sc.Dispose();
        dir.Dispose();
    }
}
