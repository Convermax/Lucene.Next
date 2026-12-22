using static Lucene.Document.Column.ColumnBatchTestUtil;
using Lucene.Document;
using Lucene.Index;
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

namespace Lucene.Document.Column;
public class TestColumnBatchDictionaryColumn : LuceneTestCase
{
    private static readonly IList<BytesRef> COLORS = ListUtils.Of(new BytesRef("blue"), new BytesRef("green"), new BytesRef("red"));
    public virtual void TestSortedSparse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // docIds 0,1,2 with ords 2,0,1 → "red","blue","green"
        w.AddBatch(SimpleBatch(3, new ArrayDictionaryColumn("color", SortedDocValuesField.TYPE, COLORS, new int[] { 0, 1, 2 }, new int[] { 2, 0, 1 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedDocValues sdv = leaf.GetSortedDocValues("color");
        AssertNotNull(sdv);
        AssertEquals(0, sdv.NextDoc());
        AssertEquals(new BytesRef("red"), sdv.LookupOrd(sdv.OrdValue()));
        AssertEquals(1, sdv.NextDoc());
        AssertEquals(new BytesRef("blue"), sdv.LookupOrd(sdv.OrdValue()));
        AssertEquals(2, sdv.NextDoc());
        AssertEquals(new BytesRef("green"), sdv.LookupOrd(sdv.OrdValue()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, sdv.NextDoc());
        // 3 distinct terms used
        AssertEquals(3, sdv.GetValueCount());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Many sparse docs reusing a small dictionary: exercises the sparse SORTED bulk path's ord→hash
    /// translation table. The dictionary contains an unused entry which must not be materialized in
    /// the segment's term universe.
    /// </summary>
    public virtual void TestSortedSparseLargeBatchReusesDictionary()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int n = 1000;
        int[] docIds = new int[n];
        int[] ords = new int[n];
        for (int i = 0; i < n; i++)
        {
            docIds[i] = i;
            // only ords 0 and 1 used; ord 2 ("red") is in the dictionary but unused
            ords[i] = i % 2;
        }

        w.AddBatch(SimpleBatch(n, new ArrayDictionaryColumn("color", SortedDocValuesField.TYPE, COLORS, docIds, ords)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedDocValues sdv = leaf.GetSortedDocValues("color");
        AssertNotNull(sdv);
        // Only two distinct terms ("blue", "green") were used.
        AssertEquals(2, sdv.GetValueCount());
        for (int i = 0; i < n; i++)
        {
            AssertEquals(i, sdv.NextDoc());
            BytesRef expected = i % 2 == 0 ? new BytesRef("blue") : new BytesRef("green");
            AssertEquals(expected, sdv.LookupOrd(sdv.OrdValue()));
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, sdv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortedDense()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // ords: blue, blue, red
        w.AddBatch(SimpleBatch(3, new ArrayDenseDictionaryColumn("color", SortedDocValuesField.TYPE, COLORS, new int[] { 0, 0, 2 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedDocValues sdv = leaf.GetSortedDocValues("color");
        AssertNotNull(sdv);
        AssertEquals(0, sdv.NextDoc());
        AssertEquals(new BytesRef("blue"), sdv.LookupOrd(sdv.OrdValue()));
        AssertEquals(1, sdv.NextDoc());
        AssertEquals(new BytesRef("blue"), sdv.LookupOrd(sdv.OrdValue()));
        AssertEquals(2, sdv.NextDoc());
        AssertEquals(new BytesRef("red"), sdv.LookupOrd(sdv.OrdValue()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, sdv.NextDoc());
        // green was in the dictionary but never used; getValueCount must reflect only used terms
        AssertEquals(2, sdv.GetValueCount());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortedSet()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // doc 0: blue, green  doc 1: red  doc 2: blue, red
        w.AddBatch(SimpleBatch(3, new ArrayDictionaryColumn("color", SortedSetDocValuesField.TYPE, COLORS, new int[] { 0, 0, 1, 2, 2 }, new int[] { 0, 1, 2, 0, 2 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedSetDocValues ssdv = leaf.GetSortedSetDocValues("color");
        AssertNotNull(ssdv);
        // doc 0: blue=0, green=1 (sorted ords)
        AssertEquals(0, ssdv.NextDoc());
        AssertEquals(2, ssdv.DocValueCount());
        AssertEquals(new BytesRef("blue"), ssdv.LookupOrd(ssdv.NextOrd()));
        AssertEquals(new BytesRef("green"), ssdv.LookupOrd(ssdv.NextOrd()));
        // doc 1: red
        AssertEquals(1, ssdv.NextDoc());
        AssertEquals(1, ssdv.DocValueCount());
        AssertEquals(new BytesRef("red"), ssdv.LookupOrd(ssdv.NextOrd()));
        // doc 2: blue, red
        AssertEquals(2, ssdv.NextDoc());
        AssertEquals(2, ssdv.DocValueCount());
        AssertEquals(new BytesRef("blue"), ssdv.LookupOrd(ssdv.NextOrd()));
        AssertEquals(new BytesRef("red"), ssdv.LookupOrd(ssdv.NextOrd()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, ssdv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortedSetDeduplicatesWithinDoc()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // doc 0: blue, blue, red — "blue" should appear only once
        w.AddBatch(SimpleBatch(1, new ArrayDictionaryColumn("color", SortedSetDocValuesField.TYPE, COLORS, new int[] { 0, 0, 0 }, new int[] { 0, 0, 2 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedSetDocValues ssdv = leaf.GetSortedSetDocValues("color");
        AssertEquals(0, ssdv.NextDoc());
        // blue + red, not blue + blue + red
        AssertEquals(2, ssdv.DocValueCount());
        AssertEquals(new BytesRef("blue"), ssdv.LookupOrd(ssdv.NextOrd()));
        AssertEquals(new BytesRef("red"), ssdv.LookupOrd(ssdv.NextOrd()));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType storedSorted = new FieldType(SortedDocValuesField.TYPE);
        storedSorted.SetStored(true);
        storedSorted.Freeze();
        w.AddBatch(SimpleBatch(2, new ArrayDictionaryColumn("color", storedSorted, COLORS, new int[] { 0, 1 }, new int[] { 2, 0 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields sf = leaf.StoredFields();
        Lucene.Document.Document doc0 = sf.Document(0);
        Lucene.Document.Document doc1 = sf.Document(1);
        AssertEquals("red", doc0.GetBinaryValue("color").Utf8ToString());
        AssertEquals("blue", doc1.GetBinaryValue("color").Utf8ToString());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDictionaryWithDuplicateEntries()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // Dictionary: ["blue", "blue", "red"] — two slots for blue
        IList<BytesRef> dict = ListUtils.Of(new BytesRef("blue"), new BytesRef("blue"), new BytesRef("red"));
        // ords 0 and 1 both mean "blue"; ord 2 means "red"
        w.AddBatch(SimpleBatch(2, new ArrayDictionaryColumn("color", SortedDocValuesField.TYPE, dict, new int[] { 0, 1 }, new int[] { 0, 1 }))); // doc 0 → ord 0 (blue), doc 1 → ord 1 (also blue)
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedDocValues sdv = leaf.GetSortedDocValues("color");
        // Both docs have "blue"; getValueCount should be 1 (not 2)
        AssertEquals(0, sdv.NextDoc());
        AssertEquals(new BytesRef("blue"), sdv.LookupOrd(sdv.OrdValue()));
        AssertEquals(1, sdv.NextDoc());
        AssertEquals(new BytesRef("blue"), sdv.LookupOrd(sdv.OrdValue()));
        AssertEquals(1, sdv.GetValueCount());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultipleBatchesDifferentDictionaries()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        IList<BytesRef> dict1 = ListUtils.Of(new BytesRef("blue"), new BytesRef("green"));
        IList<BytesRef> dict2 = ListUtils.Of(new BytesRef("green"), new BytesRef("purple"), new BytesRef("red"));
        w.AddBatch(SimpleBatch(2, new ArrayDictionaryColumn("color", SortedDocValuesField.TYPE, dict1, new int[] { 0, 1 }, new int[] { 0, 1 })));
        w.AddBatch(SimpleBatch(2, new ArrayDictionaryColumn("color", SortedDocValuesField.TYPE, dict2, new int[] { 0, 1 }, new int[] { 1, 2 }))); // purple, red
        // merge to one segment; ordinals remapped globally
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedDocValues sdv = leaf.GetSortedDocValues("color");
        AssertNotNull(sdv);
        // After merge, all 4 docs present with correct values
        for (int i = 0; i < 4; i++)
        {
            AssertEquals(i, sdv.NextDoc());
        }

        // Verify total distinct values = 4
        AssertEquals(4, sdv.GetValueCount());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMixedWithPlainDocument()
    {
        Lucene.Store.Directory dir = NewDirectory();
        // Disable auto-flush so the addBatch and addDocument share one segment; otherwise a
        // randomized tiny maxBufferedDocs can split them and TMP's size-sorted forceMerge
        // may interleave them.
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        // Batch adds doc 0 (blue) and doc 1 (red)
        w.AddBatch(SimpleBatch(2, new ArrayDictionaryColumn("color", SortedDocValuesField.TYPE, COLORS, new int[] { 0, 1 }, new int[] { 0, 2 })));
        // Plain document adds "green" for doc 2
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("color", new BytesRef("green")));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedDocValues sdv = leaf.GetSortedDocValues("color");
        // blue, green, red
        AssertEquals(3, sdv.GetValueCount());
        // Verify each doc
        AssertEquals(0, sdv.NextDoc());
        AssertEquals(new BytesRef("blue"), sdv.LookupOrd(sdv.OrdValue()));
        AssertEquals(1, sdv.NextDoc());
        AssertEquals(new BytesRef("red"), sdv.LookupOrd(sdv.OrdValue()));
        AssertEquals(2, sdv.NextDoc());
        AssertEquals(new BytesRef("green"), sdv.LookupOrd(sdv.OrdValue()));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestOutOfRangeOrdSparseThrows()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        ArrayDictionaryColumn col = new ArrayDictionaryColumn("color", SortedDocValuesField.TYPE, COLORS, new int[] { 0 }, new int[] { 5 }); // ord 5 is out of range
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, col))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestOutOfRangeOrdDenseThrows()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        ArrayDenseDictionaryColumn col = new ArrayDenseDictionaryColumn("color", SortedDocValuesField.TYPE, COLORS, new int[] { 0, 99 }); // ord 99 out of range
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(2, col))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyDictionaryThrows()
    {
        ExpectThrows(typeof(ArgumentException), (() => new ArrayDictionaryColumn("f", SortedDocValuesField.TYPE, ListUtils.Of<BytesRef>(), new int[0], new int[0])));
    }

    public virtual void TestNullDictionaryEntryThrows()
    {
        IList<BytesRef> dict = DummyArrays.AsList(new BytesRef("a"), null);
        ExpectThrows(typeof(ArgumentException), (() => new ArrayDictionaryColumn("f", SortedDocValuesField.TYPE, dict, new int[0], new int[0])));
    }

    public virtual void TestIncompatibleDocValuesTypeThrows()
    {
        // NUMERIC is not allowed for DictionaryColumn
        FieldType numericType = new FieldType();
        numericType.SetDocValuesType(DocValuesType.NUMERIC);
        numericType.Freeze();
        Lucene.Store.Directory dir = NewDirectory();
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            ArrayDictionaryColumn col = new ArrayDictionaryColumn("f", numericType, COLORS, new int[] { 0 }, new int[] { 0 });
            ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, col))));
        }

        dir.Dispose();
    }

    public virtual void TestRejectsBinaryDocValues()
    {
        // BINARY DV writer doesn't dedup terms, so DictionaryColumn buys nothing there;
        // validation should redirect to BinaryColumn.
        FieldType binaryType = new FieldType();
        binaryType.SetDocValuesType(DocValuesType.BINARY);
        binaryType.Freeze();
        Lucene.Store.Directory dir = NewDirectory();
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            ArrayDictionaryColumn col = new ArrayDictionaryColumn("f", binaryType, COLORS, new int[] { 0 }, new int[] { 0 });
            ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, col))));
            AssertTrue(e.GetMessage(), e.GetMessage().Contains("BinaryColumn"));
        }

        dir.Dispose();
    }

    public virtual void TestRejectsPoints()
    {
        FieldType pointType = new FieldType(SortedDocValuesField.TYPE);
        pointType.SetDimensions(1, sizeof(int));
        pointType.Freeze();
        Lucene.Store.Directory dir = NewDirectory();
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            ArrayDictionaryColumn col = new ArrayDictionaryColumn("f", pointType, COLORS, new int[] { 0 }, new int[] { 0 });
            ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, col))));
        }

        dir.Dispose();
    }

    public virtual void TestRejectsNumericStoredType()
    {
        // storedType() returning a numeric type should be rejected during validation
        FieldType storedSorted = new FieldType(SortedDocValuesField.TYPE);
        storedSorted.SetStored(true);
        storedSorted.Freeze();
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // Override storedType() to return INTEGER — rejected by validateDictionaryColumn
        ArrayDictionaryColumn col = new ArrayDictionaryColumn("f", storedSorted, COLORS, new int[] { 0 }, new int[] { 0 }, StoredValue.Type.INTEGER);
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, col))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvertedDictionaryColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType stringType = new FieldType();
        stringType.SetIndexOptions(IndexOptions.DOCS);
        stringType.SetOmitNorms(true);
        stringType.SetTokenized(false);
        stringType.Freeze();
        // ords 0,2,0 → "blue","red","blue"
        w.AddBatch(SimpleBatch(3, new ArrayDictionaryColumn("tag", stringType, COLORS, new int[] { 0, 1, 2 }, new int[] { 0, 2, 0 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(2, searcher.Count(new TermQuery(new Term("tag", "blue"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("tag", "red"))));
        AssertEquals(0, searcher.Count(new TermQuery(new Term("tag", "green"))));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvertedWithSortedDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType invertedDvType = new FieldType();
        invertedDvType.SetIndexOptions(IndexOptions.DOCS);
        invertedDvType.SetOmitNorms(true);
        invertedDvType.SetTokenized(false);
        invertedDvType.SetDocValuesType(DocValuesType.SORTED);
        invertedDvType.Freeze();
        // ords 0,2,0 → "blue","red","blue"
        w.AddBatch(SimpleBatch(3, new ArrayDictionaryColumn("color", invertedDvType, COLORS, new int[] { 0, 1, 2 }, new int[] { 0, 2, 0 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        // Verify inverted index
        AssertEquals(2, searcher.Count(new TermQuery(new Term("color", "blue"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("color", "red"))));
        // Verify doc values
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedDocValues dv = leaf.GetSortedDocValues("color");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(new BytesRef("blue"), dv.LookupOrd(dv.OrdValue()));
        AssertEquals(1, dv.NextDoc());
        AssertEquals(new BytesRef("red"), dv.LookupOrd(dv.OrdValue()));
        AssertEquals(2, dv.NextDoc());
        AssertEquals(new BytesRef("blue"), dv.LookupOrd(dv.OrdValue()));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvertedWithStoredBinary()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType invertedStoredType = new FieldType();
        invertedStoredType.SetIndexOptions(IndexOptions.DOCS);
        invertedStoredType.SetOmitNorms(true);
        invertedStoredType.SetTokenized(false);
        invertedStoredType.SetStored(true);
        invertedStoredType.Freeze();
        // ords 0,1,2 → "blue","green","red"
        w.AddBatch(SimpleBatch(3, new ArrayDictionaryColumn("color", invertedStoredType, COLORS, new int[] { 0, 1, 2 }, new int[] { 0, 1, 2 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(1, searcher.Count(new TermQuery(new Term("color", "blue"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("color", "green"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("color", "red"))));
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields storedFields = leaf.StoredFields();
        AssertEquals(new BytesRef("blue"), storedFields.Document(0).GetField("color").BinaryValue());
        AssertEquals(new BytesRef("green"), storedFields.Document(1).GetField("color").BinaryValue());
        AssertEquals(new BytesRef("red"), storedFields.Document(2).GetField("color").BinaryValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvertedWithStoredString()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType invertedStoredType = new FieldType();
        invertedStoredType.SetIndexOptions(IndexOptions.DOCS);
        invertedStoredType.SetOmitNorms(true);
        invertedStoredType.SetTokenized(false);
        invertedStoredType.SetStored(true);
        invertedStoredType.Freeze();
        // ords 0,1,2 → "blue","green","red"; storedType overridden to STRING
        w.AddBatch(SimpleBatch(3, new ArrayDictionaryColumn("color", invertedStoredType, COLORS, new int[] { 0, 1, 2 }, new int[] { 0, 1, 2 }, StoredValue.Type.STRING)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(1, searcher.Count(new TermQuery(new Term("color", "blue"))));
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields storedFields = leaf.StoredFields();
        AssertEquals("blue", storedFields.Document(0).GetField("color").StringValue());
        AssertEquals("green", storedFields.Document(1).GetField("color").StringValue());
        AssertEquals("red", storedFields.Document(2).GetField("color").StringValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestTokenizedDictionaryColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        IList<BytesRef> phrases = ListUtils.Of(new BytesRef("quick brown fox"), new BytesRef("lazy brown dog"), new BytesRef("quick fox jumps"));
        // ords 0,1,2 → each phrase goes to a separate doc
        w.AddBatch(SimpleBatch(3, new ArrayDictionaryColumn("text", TextField.TYPE_NOT_STORED, phrases, new int[] { 0, 1, 2 }, new int[] { 0, 1, 2 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(2, searcher.Count(new TermQuery(new Term("text", "quick"))));
        AssertEquals(2, searcher.Count(new TermQuery(new Term("text", "brown"))));
        AssertEquals(2, searcher.Count(new TermQuery(new Term("text", "fox"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("text", "lazy"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("text", "dog"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("text", "jumps"))));
        AssertEquals(0, searcher.Count(new TermQuery(new Term("text", "missing"))));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestTokenizedWithStoredString()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        IList<BytesRef> phrases = ListUtils.Of(new BytesRef("hello world"), new BytesRef("goodbye world"));
        w.AddBatch(SimpleBatch(2, new ArrayDictionaryColumn("text", TextField.TYPE_STORED, phrases, new int[] { 0, 1 }, new int[] { 0, 1 }, StoredValue.Type.STRING)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(2, searcher.Count(new TermQuery(new Term("text", "world"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("text", "hello"))));
        StoredFields storedFields = leaf.StoredFields();
        AssertEquals("hello world", storedFields.Document(0).GetField("text").StringValue());
        AssertEquals("goodbye world", storedFields.Document(1).GetField("text").StringValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomSortedCrossCheck()
    {
        int iters = AtLeast(20);
        for (int iter = 0; iter < iters; iter++)
        {
            int dictSize = TestUtil.NextInt(Random(), 1, 32);
            IList<BytesRef> dict = RandomDictionary(dictSize);
            bool dense = Random().NextBoolean();
            int numBatches = TestUtil.NextInt(Random(), 1, 4);
            using (Lucene.Store.Directory dictDir = NewDirectory())
            using (Lucene.Store.Directory plainDir = NewDirectory())
            using (Lucene.Index.IndexWriter dictW = new Lucene.Index.IndexWriter(dictDir, NewIndexWriterConfig()))
            using (Lucene.Index.IndexWriter plainW = new Lucene.Index.IndexWriter(plainDir, NewIndexWriterConfig()))
            {
                // Per-insertion-id expected term, or null if the doc has no value.
                IList<BytesRef> expected = new List<BytesRef>();
                int nextId = 0;
                for (int b = 0; b < numBatches; b++)
                {
                    int batchDocs = TestUtil.NextInt(Random(), 1, 60);
                    long[] ids = new long[batchDocs];
                    if (dense)
                    {
                        int[] ords = new int[batchDocs];
                        for (int i = 0; i < batchDocs; i++)
                        {
                            int ord = Random().NextInt(dictSize);
                            ords[i] = ord;
                            ids[i] = nextId;
                            BytesRef term = dict[ord];
                            expected.Add(term);
                            Lucene.Document.Document plainDoc = new Lucene.Document.Document();
                            plainDoc.Add(new SortedDocValuesField("f", term));
                            plainDoc.Add(new NumericDocValuesField("id", nextId));
                            plainW.AddDocument(plainDoc);
                            nextId++;
                        }

                        dictW.AddBatch(SimpleBatch(batchDocs, new ArrayDenseDictionaryColumn("f", SortedDocValuesField.TYPE, dict, ords), new ArrayDenseLongColumn("id", NumericDocValuesField.TYPE, ids)));
                    }
                    else
                    {
                        IList<int> ds = new List<int>();
                        IList<int> os = new List<int>();
                        for (int i = 0; i < batchDocs; i++)
                        {
                            ids[i] = nextId;
                            Lucene.Document.Document plainDoc = new Lucene.Document.Document();
                            plainDoc.Add(new NumericDocValuesField("id", nextId));
                            if (Random().NextInt(10) < 7)
                            {
                                int ord = Random().NextInt(dictSize);
                                ds.Add(i);
                                os.Add(ord);
                                plainDoc.Add(new SortedDocValuesField("f", dict[ord]));
                                expected.Add(dict[ord]);
                            }
                            else
                            {
                                expected.Add(null);
                            }

                            plainW.AddDocument(plainDoc);
                            nextId++;
                        }

                        int[] docIds = ds.ToArray();
                        int[] ords = os.ToArray();
                        dictW.AddBatch(SimpleBatch(batchDocs, new ArrayDictionaryColumn("f", SortedDocValuesField.TYPE, dict, docIds, ords), new ArrayDenseLongColumn("id", NumericDocValuesField.TYPE, ids)));
                    }
                }

                if (Random().NextBoolean())
                {
                    dictW.ForceMerge(1);
                    plainW.ForceMerge(1);
                }

                using (Lucene.Index.DirectoryReader dictR = DirectoryReader.Open(dictW))
                using (Lucene.Index.DirectoryReader plainR = DirectoryReader.Open(plainW))
                {
                    AssertSortedReadersEqual("f", "id", dictR, plainR, expected);
                }
            }
        }
    }

    public virtual void TestRandomSortedSetCrossCheck()
    {
        int iters = AtLeast(20);
        for (int iter = 0; iter < iters; iter++)
        {
            int dictSize = TestUtil.NextInt(Random(), 1, 16);
            IList<BytesRef> dict = RandomDictionary(dictSize);
            int numBatches = TestUtil.NextInt(Random(), 1, 4);
            // Per-insertion-id expected term SETS (deduped across the doc).
            IList<HashSet<BytesRef>> expected = new List<HashSet<BytesRef>>();
            int nextId = 0;
            using (Lucene.Store.Directory dictDir = NewDirectory())
            using (Lucene.Store.Directory plainDir = NewDirectory())
            using (Lucene.Index.IndexWriter dictW = new Lucene.Index.IndexWriter(dictDir, NewIndexWriterConfig()))
            using (Lucene.Index.IndexWriter plainW = new Lucene.Index.IndexWriter(plainDir, NewIndexWriterConfig()))
            {
                for (int b = 0; b < numBatches; b++)
                {
                    int batchDocs = TestUtil.NextInt(Random(), 1, 40);
                    IList<int> ds = new List<int>();
                    IList<int> os = new List<int>();
                    long[] ids = new long[batchDocs];
                    for (int i = 0; i < batchDocs; i++)
                    {
                        // 0..4 values per doc
                        int numValues = Random().NextInt(5);
                        HashSet<BytesRef> docTerms = new HashSet<BytesRef>();
                        Lucene.Document.Document plainDoc = new Lucene.Document.Document();
                        plainDoc.Add(new NumericDocValuesField("id", nextId));
                        ids[i] = nextId;
                        for (int v = 0; v < numValues; v++)
                        {
                            int ord = Random().NextInt(dictSize);
                            ds.Add(i);
                            os.Add(ord);
                            BytesRef term = dict[ord];
                            if (docTerms.Add(term))
                            {
                                plainDoc.Add(new SortedSetDocValuesField("f", BytesRef.DeepCopyOf(term)));
                            }
                        }

                        plainW.AddDocument(plainDoc);
                        expected.Add(docTerms);
                        nextId++;
                    }

                    int[] docIds = ds.ToArray();
                    int[] ords = os.ToArray();
                    dictW.AddBatch(SimpleBatch(batchDocs, new ArrayDictionaryColumn("f", SortedSetDocValuesField.TYPE, dict, docIds, ords), new ArrayDenseLongColumn("id", NumericDocValuesField.TYPE, ids)));
                }

                if (Random().NextBoolean())
                {
                    dictW.ForceMerge(1);
                    plainW.ForceMerge(1);
                }

                using (Lucene.Index.DirectoryReader dictR = DirectoryReader.Open(dictW))
                using (Lucene.Index.DirectoryReader plainR = DirectoryReader.Open(plainW))
                {
                    AssertSortedSetReadersEqual("f", "id", dictR, plainR, expected);
                }
            }
        }
    }

    private static IList<BytesRef> RandomDictionary(int size)
    {
        HashSet<string> uniq = new HashSet<string>();
        while (uniq.Count < size)
        {
            uniq.Add(TestUtil.RandomSimpleString(Random(), 1, 12));
        }

        IList<BytesRef> dict = new List<BytesRef>(size);
        foreach (string s in uniq)
        {
            dict.Add(new BytesRef(s));
        }

        return dict;
    }

    private static void AssertSortedReadersEqual(string field, string idField, Lucene.Index.DirectoryReader dictR, Lucene.Index.DirectoryReader plainR, IList<BytesRef> expected)
    {
        AssertEquals(expected.Count, dictR.MaxDoc());
        AssertEquals(expected.Count, plainR.MaxDoc());
        bool anyValue = expected.Stream().AnyMatch(Objects.NonNull);
        if (!anyValue)
        {
            // No doc carries a value for "f"; nothing to compare.
            return;
        }

        CheckSortedByInsertionId(field, idField, dictR, expected, "dict");
        CheckSortedByInsertionId(field, idField, plainR, expected, "plain");
    }

    private static void CheckSortedByInsertionId(string field, string idField, Lucene.Index.DirectoryReader r, IList<BytesRef> expected, string label)
    {
        int seen = 0;
        foreach (LeafReaderContext ctx in r.Leaves())
        {
            LeafReader leaf = ctx.Reader();
            NumericDocValues ids = leaf.GetNumericDocValues(idField);
            SortedDocValues dv = leaf.GetSortedDocValues(field);
            AssertNotNull(label + " reader missing id field", ids);
            int docID;
            while ((docID = ids.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                int insertionId = (int)(ids.LongValue());
                BytesRef want = expected[insertionId];
                BytesRef got = (dv != null && dv.AdvanceExact(docID)) ? dv.LookupOrd(dv.OrdValue()) : null;
                AssertEquals(label + " at insertionId " + insertionId, want, got);
                seen++;
            }
        }

        AssertEquals(label + " reader saw wrong number of docs", expected.Count, seen);
    }

    private static void AssertSortedSetReadersEqual(string field, string idField, Lucene.Index.DirectoryReader dictR, Lucene.Index.DirectoryReader plainR, IList<HashSet<BytesRef>> expected)
    {
        AssertEquals(expected.Count, dictR.MaxDoc());
        AssertEquals(expected.Count, plainR.MaxDoc());
        bool anyValue = expected.Stream().AnyMatch(((s) => !s.IsEmpty()));
        if (!anyValue)
        {
            return;
        }

        CheckSortedSetByInsertionId(field, idField, dictR, expected, "dict");
        CheckSortedSetByInsertionId(field, idField, plainR, expected, "plain");
    }

    private static void CheckSortedSetByInsertionId(string field, string idField, Lucene.Index.DirectoryReader r, IList<HashSet<BytesRef>> expected, string label)
    {
        int seen = 0;
        foreach (LeafReaderContext ctx in r.Leaves())
        {
            LeafReader leaf = ctx.Reader();
            NumericDocValues ids = leaf.GetNumericDocValues(idField);
            SortedSetDocValues dv = leaf.GetSortedSetDocValues(field);
            AssertNotNull(label + " reader missing id field", ids);
            int docID;
            while ((docID = ids.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                int insertionId = (int)(ids.LongValue());
                HashSet<BytesRef> want = expected[insertionId];
                HashSet<BytesRef> got = (dv != null && dv.AdvanceExact(docID)) ? Collect(dv) : Set.Of<BytesRef>();
                AssertEquals(label + " at insertionId " + insertionId, want, got);
                seen++;
            }
        }

        AssertEquals(label + " reader saw wrong number of docs", expected.Count, seen);
    }

    private static HashSet<BytesRef> Collect(SortedSetDocValues dv)
    {
        HashSet<BytesRef> @out = new HashSet<BytesRef>();
        for (int i = 0; i < dv.DocValueCount(); i++)
        {
            @out.Add(BytesRef.DeepCopyOf(dv.LookupOrd(dv.NextOrd())));
        }

        return @out;
    }
}