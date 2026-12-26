using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Spell;

public class TestDirectSpellChecker : LuceneTestCase
{
    public virtual void TestInternalLevenshteinDistance()
    {
        DirectSpellChecker spellchecker = new DirectSpellChecker();
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Keyword, true);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, analyzer);

        string[] termsToAdd = new string[] { "metanoia", "metanoian", "metanoiai", "metanoias", "metanoi𐑍" };
        for (int i = 0; i < termsToAdd.Length; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("repentance", termsToAdd[i], Field.Store.No));
            writer.AddDocument(doc);
        }

        IndexReader ir = writer.GetReader();
        string misspelled = "metanoix";
        SuggestWord[] similar = spellchecker.SuggestSimilar(new Term("repentance", misspelled), 4, ir, SuggestMode.SuggestWhenNotInIndex);
        AssertTrue(similar.Length == 4);

        IStringDistance sd = spellchecker.Distance;
        AssertTrue(sd is LuceneLevenshteinDistance);
        foreach (SuggestWord word in similar)
        {
            AssertTrue(word.Score == sd.GetDistance(word.String, misspelled));
            AssertTrue(word.Score == sd.GetDistance(misspelled, word.String));
        }

        IOUtils.Dispose(ir, writer, dir, analyzer);
    }

    public virtual void TestSimpleExamples()
    {
        DirectSpellChecker spellChecker = new DirectSpellChecker();
        spellChecker.MinQueryLength = 0;
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, analyzer);

        for (int i = 0; i < 20; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("numbers", English.IntToEnglish(i), Field.Store.No));
            writer.AddDocument(doc);
        }

        IndexReader ir = writer.GetReader();

        SuggestWord[] similar = spellChecker.SuggestSimilar(new Term("numbers", "fvie"), 2, ir, SuggestMode.SuggestWhenNotInIndex);
        AssertTrue(similar.Length > 0);
        AssertEquals("five", similar[0].String);

        similar = spellChecker.SuggestSimilar(new Term("numbers", "five"), 2, ir, SuggestMode.SuggestWhenNotInIndex);
        if (similar.Length > 0)
        {
            AssertFalse(similar[0].String.Equals("five")); // don't suggest a word for itself
        }

        similar = spellChecker.SuggestSimilar(new Term("numbers", "fvie"), 2, ir, SuggestMode.SuggestWhenNotInIndex);
        AssertTrue(similar.Length > 0);
        AssertEquals("five", similar[0].String);

        similar = spellChecker.SuggestSimilar(new Term("numbers", "fiv"), 2, ir, SuggestMode.SuggestWhenNotInIndex);
        AssertTrue(similar.Length > 0);
        AssertEquals("five", similar[0].String);

        similar = spellChecker.SuggestSimilar(new Term("numbers", "fives"), 2, ir, SuggestMode.SuggestWhenNotInIndex);
        AssertTrue(similar.Length > 0);
        AssertEquals("five", similar[0].String);

        AssertTrue(similar.Length > 0);
        similar = spellChecker.SuggestSimilar(new Term("numbers", "fie"), 2, ir, SuggestMode.SuggestWhenNotInIndex);
        AssertEquals("five", similar[0].String);

        // add some more documents
        for (int i = 1000; i < 1100; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("numbers", English.IntToEnglish(i), Field.Store.No));
            writer.AddDocument(doc);
        }

        ir.Dispose();
        ir = writer.GetReader();

        // look ma, no spellcheck index rebuild
        similar = spellChecker.SuggestSimilar(new Term("numbers", "tousand"), 10, ir, SuggestMode.SuggestWhenNotInIndex);
        AssertTrue(similar.Length > 0);
        AssertEquals("thousand", similar[0].String);

        IOUtils.Dispose(ir, writer, dir, analyzer);
    }

    public virtual void TestOptions()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, analyzer);

        Document doc = new Document();
        doc.Add(NewTextField("text", "foobar", Field.Store.No));
        writer.AddDocument(doc);
        doc.Add(NewTextField("text", "foobar", Field.Store.No));
        writer.AddDocument(doc);
        doc.Add(NewTextField("text", "foobaz", Field.Store.No));
        writer.AddDocument(doc);
        doc.Add(NewTextField("text", "fobar", Field.Store.No));
        writer.AddDocument(doc);

        IndexReader ir = writer.GetReader();

        DirectSpellChecker spellChecker = new DirectSpellChecker();
        spellChecker.MaxQueryFrequency = 0F;
        SuggestWord[] similar = spellChecker.SuggestSimilar(new Term("text", "fobar"), 1, ir, SuggestMode.SuggestMorePopular);
        AssertEquals(0, similar.Length);

        // confirm that a term shorter than minQueryLength is not spellchecked
        spellChecker = new DirectSpellChecker(); // reset defaults
        spellChecker.MinQueryLength = 5;
        similar = spellChecker.SuggestSimilar(new Term("text", "foba"), 1, ir, SuggestMode.SuggestMorePopular);
        AssertEquals(0, similar.Length);

        // confirm that a term longer than maxQueryLength is not spellchecked
        spellChecker = new DirectSpellChecker(); // reset defaults
        spellChecker.MaxQueryLength = 5;
        similar = spellChecker.SuggestSimilar(new Term("text", "foobrr"), 1, ir, SuggestMode.SuggestMorePopular);
        AssertEquals(0, similar.Length);

        spellChecker = new DirectSpellChecker(); // reset defaults
        spellChecker.MaxEdits = 1;
        similar = spellChecker.SuggestSimilar(new Term("text", "foobazzz"), 1, ir, SuggestMode.SuggestMorePopular);
        AssertEquals(0, similar.Length);

        spellChecker = new DirectSpellChecker(); // reset defaults
        spellChecker.Accuracy = 0.9F;
        similar = spellChecker.SuggestSimilar(new Term("text", "foobazzz"), 1, ir, SuggestMode.SuggestMorePopular);
        AssertEquals(0, similar.Length);

        spellChecker = new DirectSpellChecker(); // reset defaults
        spellChecker.MinPrefix = 0;
        similar = spellChecker.SuggestSimilar(new Term("text", "roobaz"), 1, ir, SuggestMode.SuggestMorePopular);
        AssertEquals(1, similar.Length);
        similar = spellChecker.SuggestSimilar(new Term("text", "roobaz"), 1, ir, SuggestMode.SuggestMorePopular);

        spellChecker = new DirectSpellChecker(); // reset defaults
        spellChecker.MinPrefix = 1;
        similar = spellChecker.SuggestSimilar(new Term("text", "roobaz"), 1, ir, SuggestMode.SuggestMorePopular);
        AssertEquals(0, similar.Length);

        spellChecker = new DirectSpellChecker(); // reset defaults
        spellChecker.MaxEdits = 2;
        similar = spellChecker.SuggestSimilar(new Term("text", "fobar"), 2, ir, SuggestMode.SuggestAlways);
        AssertEquals(2, similar.Length);

        IOUtils.Dispose(ir, writer, dir, analyzer);
    }

    public virtual void TestBogusField()
    {
        DirectSpellChecker spellChecker = new DirectSpellChecker();
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, analyzer);

        for (int i = 0; i < 20; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("numbers", English.IntToEnglish(i), Field.Store.No));
            writer.AddDocument(doc);
        }

        IndexReader ir = writer.GetReader();

        SuggestWord[] similar = spellChecker.SuggestSimilar(new Term("bogusFieldBogusField", "fvie"), 2, ir, SuggestMode.SuggestWhenNotInIndex);
        AssertEquals(0, similar.Length);

        IOUtils.Dispose(ir, writer, dir, analyzer);
    }

    // simple test that transpositions work, we suggest five for fvie with ed=1
    public virtual void TestTransposition()
    {
        DirectSpellChecker spellChecker = new DirectSpellChecker();
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, analyzer);

        for (int i = 0; i < 20; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("numbers", English.IntToEnglish(i), Field.Store.No));
            writer.AddDocument(doc);
        }

        IndexReader ir = writer.GetReader();

        SuggestWord[] similar = spellChecker.SuggestSimilar(new Term("numbers", "fvie"), 1, ir, SuggestMode.SuggestWhenNotInIndex);
        AssertEquals(1, similar.Length);
        AssertEquals("five", similar[0].String);

        IOUtils.Dispose(ir, writer, dir, analyzer);
    }

    // simple test that transpositions work, we suggest seventeen for seevntene with ed=2
    public virtual void TestTransposition2()
    {
        DirectSpellChecker spellChecker = new DirectSpellChecker();
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, analyzer);

        for (int i = 0; i < 20; i++)
        {
            Document doc = new Document();
            doc.Add(NewTextField("numbers", English.IntToEnglish(i), Field.Store.No));
            writer.AddDocument(doc);
        }

        IndexReader ir = writer.GetReader();

        SuggestWord[] similar = spellChecker.SuggestSimilar(new Term("numbers", "seevntene"), 2, ir, SuggestMode.SuggestWhenNotInIndex);
        AssertEquals(1, similar.Length);
        AssertEquals("seventeen", similar[0].String);

        IOUtils.Dispose(ir, writer, dir, analyzer);
    }
}
