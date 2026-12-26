using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Index;

public class TestTermVectorsWriter : LuceneTestCase
{
    // LUCENE-1442
    public virtual void TestDoubleOffsetCounting()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType customType = new FieldType(StringField.TypeNotStored);
        customType.StoreTermVectors = true;
        customType.StoreTermVectorPositions = true;
        customType.StoreTermVectorOffsets = true;
        Field f = NewField("field", "abcd", customType);
        doc.Add(f);
        doc.Add(f);
        Field f2 = NewField("field", "", customType);
        doc.Add(f2);
        doc.Add(f);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        Terms vector = r.GetTermVectors()[0].GetTerms("field");
        AssertNotNull(vector);
        TermsEnum termsEnum = vector.GetIterator();
        AssertNotNull(termsEnum.Next());
        AssertEquals("", termsEnum.Term.Utf8ToString());
        // Token "" occurred once
        AssertEquals(1, termsEnum.TotalTermFreq);
        PostingsEnum dpEnum = termsEnum.GetPostings(null, PostingsEnum.All);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(8, dpEnum.StartOffset);
        AssertEquals(8, dpEnum.EndOffset);
        AssertEquals(DocIdSetIterator.NoMoreDocs, dpEnum.NextDoc());
        // Token "abcd" occurred three times
        AssertEquals(new BytesRef("abcd"), termsEnum.Next());
        dpEnum = termsEnum.GetPostings(dpEnum, PostingsEnum.All);
        AssertEquals(3, termsEnum.TotalTermFreq);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset);
        AssertEquals(4, dpEnum.EndOffset);
        dpEnum.NextPosition();
        AssertEquals(4, dpEnum.StartOffset);
        AssertEquals(8, dpEnum.EndOffset);
        dpEnum.NextPosition();
        AssertEquals(8, dpEnum.StartOffset);
        AssertEquals(12, dpEnum.EndOffset);
        AssertEquals(DocIdSetIterator.NoMoreDocs, dpEnum.NextDoc());
        AssertNull(termsEnum.Next());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1442
    public virtual void TestDoubleOffsetCounting2()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TypeNotStored);
        customType.StoreTermVectors = true;
        customType.StoreTermVectorPositions = true;
        customType.StoreTermVectorOffsets = true;
        Field f = NewField("field", "abcd", customType);
        doc.Add(f);
        doc.Add(f);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        TermsEnum termsEnum = r.GetTermVectors()[0].GetTerms("field").GetIterator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.GetPostings(null, PostingsEnum.All);
        AssertEquals(2, termsEnum.TotalTermFreq);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset);
        AssertEquals(4, dpEnum.EndOffset);
        dpEnum.NextPosition();
        AssertEquals(5, dpEnum.StartOffset);
        AssertEquals(9, dpEnum.EndOffset);
        AssertEquals(DocIdSetIterator.NoMoreDocs, dpEnum.NextDoc());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1448
    public virtual void TestEndOffsetPositionCharAnalyzer()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TypeNotStored);
        customType.StoreTermVectors = true;
        customType.StoreTermVectorPositions = true;
        customType.StoreTermVectorOffsets = true;
        Field f = NewField("field", "abcd   ", customType);
        doc.Add(f);
        doc.Add(f);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        TermsEnum termsEnum = r.GetTermVectors()[0].GetTerms("field").GetIterator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.GetPostings(null, PostingsEnum.All);
        AssertEquals(2, termsEnum.TotalTermFreq);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset);
        AssertEquals(4, dpEnum.EndOffset);
        dpEnum.NextPosition();
        AssertEquals(8, dpEnum.StartOffset);
        AssertEquals(12, dpEnum.EndOffset);
        AssertEquals(DocIdSetIterator.NoMoreDocs, dpEnum.NextDoc());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1448
    public virtual void TestEndOffsetPositionWithCachingTokenFilter()
    {
        Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(analyzer));
        Document doc = new Document();
        using (TokenStream stream = new CachingTokenFilter(analyzer.GetTokenStream("field", "abcd   ")))
        {
            FieldType customType = new FieldType(TextField.TypeNotStored);
            customType.StoreTermVectors = true;
            customType.StoreTermVectorPositions = true;
            customType.StoreTermVectorOffsets = true;
            Field f = new Field("field", stream, customType);
            doc.Add(f);
            doc.Add(f);
            w.AddDocument(doc);
        }

        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        TermsEnum termsEnum = r.GetTermVectors()[0].GetTerms("field").GetIterator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.GetPostings(null, PostingsEnum.All);
        AssertEquals(2, termsEnum.TotalTermFreq);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset);
        AssertEquals(4, dpEnum.EndOffset);
        dpEnum.NextPosition();
        AssertEquals(8, dpEnum.StartOffset);
        AssertEquals(12, dpEnum.EndOffset);
        AssertEquals(DocIdSetIterator.NoMoreDocs, dpEnum.NextDoc());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1448
    public virtual void TestEndOffsetPositionStopFilter()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Simple, true, MockTokenFilter.EnglishStopset)));
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TypeNotStored);
        customType.StoreTermVectors = true;
        customType.StoreTermVectorPositions = true;
        customType.StoreTermVectorOffsets = true;
        Field f = NewField("field", "abcd the", customType);
        doc.Add(f);
        doc.Add(f);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        TermsEnum termsEnum = r.GetTermVectors()[0].GetTerms("field").GetIterator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.GetPostings(null, PostingsEnum.All);
        AssertEquals(2, termsEnum.TotalTermFreq);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset);
        AssertEquals(4, dpEnum.EndOffset);
        dpEnum.NextPosition();
        AssertEquals(9, dpEnum.StartOffset);
        AssertEquals(13, dpEnum.EndOffset);
        AssertEquals(DocIdSetIterator.NoMoreDocs, dpEnum.NextDoc());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1448
    public virtual void TestEndOffsetPositionStandard()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TypeNotStored);
        customType.StoreTermVectors = true;
        customType.StoreTermVectorPositions = true;
        customType.StoreTermVectorOffsets = true;
        Field f = NewField("field", "abcd the  ", customType);
        Field f2 = NewField("field", "crunch man", customType);
        doc.Add(f);
        doc.Add(f2);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        TermsEnum termsEnum = r.GetTermVectors()[0].GetTerms("field").GetIterator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.GetPostings(null, PostingsEnum.All);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset);
        AssertEquals(4, dpEnum.EndOffset);
        AssertNotNull(termsEnum.Next());
        dpEnum = termsEnum.GetPostings(dpEnum, PostingsEnum.All);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(11, dpEnum.StartOffset);
        AssertEquals(17, dpEnum.EndOffset);
        AssertNotNull(termsEnum.Next());
        dpEnum = termsEnum.GetPostings(dpEnum, PostingsEnum.All);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(18, dpEnum.StartOffset);
        AssertEquals(21, dpEnum.EndOffset);
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1448
    public virtual void TestEndOffsetPositionStandardEmptyField()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TypeNotStored);
        customType.StoreTermVectors = true;
        customType.StoreTermVectorPositions = true;
        customType.StoreTermVectorOffsets = true;
        Field f = NewField("field", "", customType);
        Field f2 = NewField("field", "crunch man", customType);
        doc.Add(f);
        doc.Add(f2);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        TermsEnum termsEnum = r.GetTermVectors()[0].GetTerms("field").GetIterator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.GetPostings(null, PostingsEnum.All);
        AssertEquals(1, (int)termsEnum.TotalTermFreq);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(1, dpEnum.StartOffset);
        AssertEquals(7, dpEnum.EndOffset);
        AssertNotNull(termsEnum.Next());
        dpEnum = termsEnum.GetPostings(dpEnum, PostingsEnum.All);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(8, dpEnum.StartOffset);
        AssertEquals(11, dpEnum.EndOffset);
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1448
    public virtual void TestEndOffsetPositionStandardEmptyField2()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType customType = new FieldType(TextField.TypeNotStored);
        customType.StoreTermVectors = true;
        customType.StoreTermVectorPositions = true;
        customType.StoreTermVectorOffsets = true;
        Field f = NewField("field", "abcd", customType);
        doc.Add(f);
        doc.Add(NewField("field", "", customType));
        Field f2 = NewField("field", "crunch", customType);
        doc.Add(f2);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        TermsEnum termsEnum = r.GetTermVectors()[0].GetTerms("field").GetIterator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.GetPostings(null, PostingsEnum.All);
        AssertEquals(1, (int)termsEnum.TotalTermFreq);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset);
        AssertEquals(4, dpEnum.EndOffset);
        AssertNotNull(termsEnum.Next());
        dpEnum = termsEnum.GetPostings(dpEnum, PostingsEnum.All);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
        dpEnum.NextPosition();
        AssertEquals(6, dpEnum.StartOffset);
        AssertEquals(12, dpEnum.EndOffset);
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1168
    public virtual void TestTermVectorCorruption()
    {
        Directory dir = NewDirectory();
        for (int iter = 0; iter < 2; iter++)
        {
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.MaxBufferedDocs = 2;
            iwc.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
            iwc.MergeScheduler = new SerialMergeScheduler();
            iwc.MergePolicy = new LogDocMergePolicy();
            IndexWriter writer = new IndexWriter(dir, iwc);
            Document document = new Document();
            FieldType customType = new FieldType();
            customType.IsStored = true;
            Field storedField = NewField("stored", "stored", customType);
            document.Add(storedField);
            writer.AddDocument(document);
            writer.AddDocument(document);
            document = new Document();
            document.Add(storedField);
            FieldType customType2 = new FieldType(StringField.TypeNotStored);
            customType2.StoreTermVectors = true;
            customType2.StoreTermVectorPositions = true;
            customType2.StoreTermVectorOffsets = true;
            Field termVectorField = NewField("termVector", "termVector", customType2);
            document.Add(termVectorField);
            writer.AddDocument(document);
            writer.ForceMerge(1);
            writer.Dispose();
            IndexReader reader = DirectoryReader.Open(dir);
            StoredFields storedFields = reader.GetStoredFields();
            TermVectors termVectors = reader.GetTermVectors();
            for (int i = 0; i < reader.NumDocs; i++)
            {
                storedFields.GetDocument(i);
                Fields? dummy = termVectors[i];
            }

            reader.Dispose();
            IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc1.MaxBufferedDocs = 2;
            iwc1.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
            iwc1.MergeScheduler = new SerialMergeScheduler();
            iwc1.MergePolicy = new LogDocMergePolicy();
            writer = new IndexWriter(dir, iwc1);
            Directory[] indexDirs = new[]
            {
                new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(dir))
            };
            writer.AddIndexes(indexDirs);
            writer.ForceMerge(1);
            writer.Dispose();
        }

        dir.Dispose();
    }

    // LUCENE-1168
    public virtual void TestTermVectorCorruption2()
    {
        Directory dir = NewDirectory();
        for (int iter = 0; iter < 2; iter++)
        {
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.MaxBufferedDocs = 2;
            iwc.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
            iwc.MergeScheduler = new SerialMergeScheduler();
            iwc.MergePolicy = new LogDocMergePolicy();
            IndexWriter writer = new IndexWriter(dir, iwc);
            Document document = new Document();
            FieldType customType = new FieldType();
            customType.IsStored = true;
            Field storedField = NewField("stored", "stored", customType);
            document.Add(storedField);
            writer.AddDocument(document);
            writer.AddDocument(document);
            document = new Document();
            document.Add(storedField);
            FieldType customType2 = new FieldType(StringField.TypeNotStored);
            customType2.StoreTermVectors = true;
            customType2.StoreTermVectorPositions = true;
            customType2.StoreTermVectorOffsets = true;
            Field termVectorField = NewField("termVector", "termVector", customType2);
            document.Add(termVectorField);
            writer.AddDocument(document);
            writer.ForceMerge(1);
            writer.Dispose();
            IndexReader reader = DirectoryReader.Open(dir);
            AssertNull(reader.GetTermVectors()[0]);
            AssertNull(reader.GetTermVectors()[1]);
            AssertNotNull(reader.GetTermVectors()[2]);
            reader.Dispose();
        }

        dir.Dispose();
    }

    // LUCENE-1168
    public virtual void TestTermVectorCorruption3()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        iwc.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
        iwc.MergeScheduler = new SerialMergeScheduler();
        iwc.MergePolicy = new LogDocMergePolicy();
        IndexWriter writer = new IndexWriter(dir, iwc);
        Document document = new Document();
        FieldType customType = new FieldType();
        customType.IsStored = true;
        Field storedField = NewField("stored", "stored", customType);
        document.Add(storedField);
        FieldType customType2 = new FieldType(StringField.TypeNotStored);
        customType2.StoreTermVectors = true;
        customType2.StoreTermVectorPositions = true;
        customType2.StoreTermVectorOffsets = true;
        Field termVectorField = NewField("termVector", "termVector", customType2);
        document.Add(termVectorField);
        for (int i = 0; i < 10; i++)
            writer.AddDocument(document);
        writer.Dispose();
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.MaxBufferedDocs = 2;
        iwc1.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
        iwc1.MergeScheduler = new SerialMergeScheduler();
        iwc1.MergePolicy = new LogDocMergePolicy();
        writer = new IndexWriter(dir, iwc1);
        for (int i = 0; i < 6; i++)
            writer.AddDocument(document);
        writer.ForceMerge(1);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        StoredFields storedFields = reader.GetStoredFields();
        TermVectors termVectors = reader.GetTermVectors();
        for (int i = 0; i < 10; i++)
        {
            Fields? dummy = termVectors[i];
            storedFields.GetDocument(i);
        }

        reader.Dispose();
        dir.Dispose();
    }

    // LUCENE-1008
    public virtual void TestNoTermVectorAfterTermVector()
    {
        Directory dir = NewDirectory();
        IndexWriter iw = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document document = new Document();
        FieldType customType2 = new FieldType(TextField.TypeNotStored);
        customType2.StoreTermVectors = true;
        customType2.StoreTermVectorPositions = true;
        customType2.StoreTermVectorOffsets = true;
        document.Add(NewField("tvtest", "a b c", customType2));
        iw.AddDocument(document);
        document = new Document();
        document.Add(NewTextField("tvtest", "x y z", Field.Store.No));
        iw.AddDocument(document);
        // Make first segment
        iw.Commit();
        FieldType customType = new FieldType(TextField.TypeNotStored);
        customType.StoreTermVectors = true;
        document = new Document();
        document.Add(NewField("tvtest", "a b c", customType));
        iw.AddDocument(document);
        // Make 2nd segment
        iw.Commit();
        iw.ForceMerge(1);
        iw.Dispose();
        dir.Dispose();
    }

    // LUCENE-1010
    public virtual void TestNoTermVectorAfterTermVectorMerge()
    {
        Directory dir = NewDirectory();
        IndexWriter iw = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document document = new Document();
        FieldType customType = new FieldType(TextField.TypeNotStored);
        customType.StoreTermVectors = true;
        document.Add(NewField("tvtest", "a b c", customType));
        iw.AddDocument(document);
        iw.Commit();
        document = new Document();
        document.Add(NewTextField("tvtest", "x y z", Field.Store.No));
        iw.AddDocument(document);
        // Make first segment
        iw.Commit();
        iw.ForceMerge(1);
        FieldType customType2 = new FieldType(TextField.TypeNotStored);
        customType2.StoreTermVectors = true;
        document.Add(NewField("tvtest", "a b c", customType2));
        document = new Document();
        iw.AddDocument(document);
        // Make 2nd segment
        iw.Commit();
        iw.ForceMerge(1);
        iw.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// In a single doc, for the same field, mix the term vectors up
    /// </summary>
    public virtual void TestInconsistentTermVectorOptions()
    {
        FieldType a, b;
        // no vectors + vectors
        a = new FieldType(TextField.TypeNotStored);
        b = new FieldType(TextField.TypeNotStored);
        b.StoreTermVectors = true;
        DoTestMixup(a, b);
        // vectors + vectors with pos
        a = new FieldType(TextField.TypeNotStored);
        a.StoreTermVectors = true;
        b = new FieldType(TextField.TypeNotStored);
        b.StoreTermVectors = true;
        b.StoreTermVectorPositions = true;
        DoTestMixup(a, b);
        // vectors + vectors with off
        a = new FieldType(TextField.TypeNotStored);
        a.StoreTermVectors = true;
        b = new FieldType(TextField.TypeNotStored);
        b.StoreTermVectors = true;
        b.StoreTermVectorOffsets = true;
        DoTestMixup(a, b);
        // vectors with pos + vectors with pos + off
        a = new FieldType(TextField.TypeNotStored);
        a.StoreTermVectors = true;
        a.StoreTermVectorPositions = true;
        b = new FieldType(TextField.TypeNotStored);
        b.StoreTermVectors = true;
        b.StoreTermVectorPositions = true;
        b.StoreTermVectorOffsets = true;
        DoTestMixup(a, b);
        // vectors with pos + vectors with pos + pay
        a = new FieldType(TextField.TypeNotStored);
        a.StoreTermVectors = true;
        a.StoreTermVectorPositions = true;
        b = new FieldType(TextField.TypeNotStored);
        b.StoreTermVectors = true;
        b.StoreTermVectorPositions = true;
        b.StoreTermVectorPayloads = true;
        DoTestMixup(a, b);
    }

    private void DoTestMixup(FieldType ft1, FieldType ft2)
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        // add 3 good docs
        for (int i = 0; i < 3; i++)
        {
            Document subdoc = new Document();
            subdoc.Add(new StringField("id", Convert.ToString(i), Field.Store.No));
            iw.AddDocument(subdoc);
        }

        // add broken doc
        Document doc = new Document();
        doc.Add(new Field("field", "value1", ft1));
        doc.Add(new Field("field", "value2", ft2));
        // ensure broken doc hits exception
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => iw.AddDocument(doc));
        AssertNotNull(expected.GetMessage());
        MatcherAssert.AssertThat(expected.GetMessage(), AnyOf(StartsWith("all instances of a given field name must have the same term vectors settings"), StartsWith("Inconsistency of field data structures across documents for field [field]")));
        // ensure good docs are still ok
        IndexReader ir = iw.GetReader();
        AssertEquals(3, ir.NumDocs);
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    // LUCENE-5611: don't abort segment when term vector settings are wrong
    public virtual void TestNoAbortOnBadTVSettings()
    {
        Directory dir = NewDirectory();
        // Don't use RandomIndexWriter because we want to be sure both docs go to 1 seg:
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter iw = new IndexWriter(dir, iwc);
        Document doc = new Document();
        iw.AddDocument(doc);
        FieldType ft = new FieldType(StoredField.Type);
        ft.StoreTermVectors = true;
        ft.Freeze();
        doc.Add(new Field("field", "value", ft));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            iw.AddDocument(doc);
        });
        IndexReader r = DirectoryReader.Open(iw);
        // Make sure the exc didn't lose our first document:
        AssertEquals(1, r.NumDocs);
        iw.Dispose();
        r.Dispose();
        dir.Dispose();
    }
}
