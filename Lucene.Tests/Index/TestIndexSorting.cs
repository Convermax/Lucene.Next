using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Support.MatcherAssert.Matchers;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Index;

public class TestIndexSorting : LuceneTestCase
{
    internal class AssertingNeedsIndexSortCodec : FilterCodec
    {
        internal bool needsIndexSort;
        internal int numCalls;
        internal AssertingNeedsIndexSortCodec() : base(TestUtil.GetDefaultCodec().GetName(), TestUtil.GetDefaultCodec())
        {
        }

        public override PointsFormat PointsFormat()
        {
            PointsFormat pf = @delegate.PointsFormat();
            return new AnonymousPointsFormat(this, pf);
        }

        private sealed class AnonymousPointsWriter : PointsWriter
        {
            public override void Merge(MergeState mergeState)
            {
                // For single segment merge we cannot infer if the segment is already sorted or not.
                if (mergeState.docMaps.Length > 1)
                {
                    AssertEquals(this.pclass.needsIndexSort, mergeState.needsIndexSort);
                }

                ++this.pclass.numCalls;
                writer.Merge(mergeState);
            }

            public override void WriteField(FieldInfo fieldInfo, PointsReader values)
            {
                writer.WriteField(fieldInfo, values);
            }

            public override void Finish()
            {
                writer.Finish();
            }

            public override void Dispose()
            {
                writer.Dispose();
            }

            private readonly AssertingNeedsIndexSortCodec pclass;
            private readonly PointsWriter writer;
            public AnonymousPointsWriter(AssertingNeedsIndexSortCodec pclass, PointsWriter writer)
            {
                this.pclass = pclass;
                this.writer = writer;
            }
        }

        private sealed class AnonymousPointsFormat : PointsFormat
        {
            public override PointsWriter FieldsWriter(SegmentWriteState state)
            {
                PointsWriter writer = pf.FieldsWriter(state);
                return new AnonymousPointsWriter(pclass, writer);
            }

            public override PointsReader FieldsReader(SegmentReadState state)
            {
                return pf.FieldsReader(state);
            }

            private readonly PointsFormat pf;
            private readonly AssertingNeedsIndexSortCodec pclass;
            public AnonymousPointsFormat(AssertingNeedsIndexSortCodec pclass, PointsFormat pf)
            {
                this.pclass = pclass;
                this.pf = pf;
            }
        }
    }

    private static void AssertNeedsIndexSortMerge(SortField sortField, Action<Lucene.Documents.Document> defaultValueConsumer, Action<Lucene.Documents.Document> randomValueConsumer)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        AssertingNeedsIndexSortCodec codec = new AssertingNeedsIndexSortCodec();
        iwc.SetCodec(codec);
        Sort indexSort = new Sort(sortField, new SortField("id", SortField.Type.INT));
        iwc.SetIndexSort(indexSort);
        LogMergePolicy policy = NewLogMergePolicy();
        // make sure that merge factor is always > 2 and target search concurrency is no more than 1 to
        // avoid creating merges that are accidentally sorted
        policy.SetTargetSearchConcurrency(1);
        if (policy.GetMergeFactor() <= 2)
        {
            policy.SetMergeFactor(3);
        }

        iwc.SetMergePolicy(policy);
        // add already sorted documents
        codec.numCalls = 0;
        codec.needsIndexSort = false;
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        bool withValues = Random().NextBoolean();
        for (int i = 100; i < 200; i++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
            doc.Add(new NumericDocValuesField("id", i));
            doc.Add(new IntPoint("point", Random().NextInt()));
            if (withValues)
            {
                defaultValueConsumer.Accept(doc);
            }

            w.AddDocument(doc);
            if (i % 10 == 0)
            {
                w.Commit();
            }
        }

        HashSet<int> deletedDocs = new HashSet<int>();
        int num = Random().NextInt(20);
        for (int i = 0; i < num; i++)
        {
            int nextDoc = Random().NextInt(100);
            w.DeleteDocuments(new Term("id", Convert.ToString(nextDoc)));
            deletedDocs.Add(nextDoc);
        }

        w.Commit();
        w.WaitForMerges();
        w.ForceMerge(1);
        AssertTrue(codec.numCalls > 0);
        // merge sort is needed
        w.DeleteAll();
        codec.numCalls = 0;
        codec.needsIndexSort = true;
        for (int i = 10; i >= 0; i--)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
            doc.Add(new NumericDocValuesField("id", i));
            doc.Add(new IntPoint("point", Random().NextInt()));
            if (withValues)
            {
                defaultValueConsumer.Accept(doc);
            }

            w.AddDocument(doc);
            w.Commit();
        }

        w.Commit();
        w.WaitForMerges();
        w.ForceMerge(1);
        AssertTrue(codec.numCalls > 0);
        // segment sort is needed
        codec.needsIndexSort = true;
        codec.numCalls = 0;
        for (int i = 201; i < 300; i++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
            doc.Add(new NumericDocValuesField("id", i));
            doc.Add(new IntPoint("point", Random().NextInt()));
            randomValueConsumer.Accept(doc);
            w.AddDocument(doc);
            if (i % 10 == 0)
            {
                w.Commit();
            }
        }

        w.Commit();
        w.WaitForMerges();
        w.ForceMerge(1);
        AssertTrue(codec.numCalls > 0);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNumericAlreadySorted()
    {
        AssertNeedsIndexSortMerge(new SortField("foo", SortField.Type.INT), ((doc) => doc.Add(new NumericDocValuesField("foo", 0))), ((doc) => doc.Add(new NumericDocValuesField("foo", Random().NextInt()))));
    }

    public virtual void TestStringAlreadySorted()
    {
        AssertNeedsIndexSortMerge(new SortField("foo", SortField.Type.STRING), ((doc) => doc.Add(new SortedDocValuesField("foo", NewBytesRef("default")))), ((doc) => doc.Add(new SortedDocValuesField("foo", TestUtil.RandomBinaryTerm(Random())))));
    }

    public virtual void TestMultiValuedNumericAlreadySorted()
    {
        AssertNeedsIndexSortMerge(new SortedNumericSortField("foo", SortField.Type.INT), ((doc) =>
        {
            doc.Add(new SortedNumericDocValuesField("foo", int.MinValue));
            int num = Random().NextInt(5);
            for (int j = 0; j < num; j++)
            {
                doc.Add(new SortedNumericDocValuesField("foo", Random().NextInt()));
            }
        }), ((doc) =>
        {
            int num = Random().NextInt(5);
            for (int j = 0; j < num; j++)
            {
                doc.Add(new SortedNumericDocValuesField("foo", Random().NextInt()));
            }
        }));
    }

    public virtual void TestMultiValuedStringAlreadySorted()
    {
        AssertNeedsIndexSortMerge(new SortedSetSortField("foo", false), ((doc) =>
        {
            doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("")));
            int num = Random().NextInt(5);
            for (int j = 0; j < num; j++)
            {
                doc.Add(new SortedSetDocValuesField("foo", TestUtil.RandomBinaryTerm(Random())));
            }
        }), ((doc) =>
        {
            int num = Random().NextInt(5);
            for (int j = 0; j < num; j++)
            {
                doc.Add(new SortedSetDocValuesField("foo", TestUtil.RandomBinaryTerm(Random())));
            }
        }));
    }

    public virtual void TestBasicString()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortField("foo", SortField.Type.STRING));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new SortedDocValuesField("foo", NewBytesRef("zzz")));
        w.AddDocument(doc);
        // so we get more than one segment, so that forceMerge actually does merge, since we only get a
        // sorted segment by merging:
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new SortedDocValuesField("foo", NewBytesRef("aaa")));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new SortedDocValuesField("foo", NewBytesRef("mmm")));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        SortedDocValues values = leaf.GetSortedDocValues("foo");
        AssertEquals(0, values.NextDoc());
        AssertEquals("aaa", values.LookupOrd(values.OrdValue()).Utf8ToString());
        AssertEquals(1, values.NextDoc());
        AssertEquals("mmm", values.LookupOrd(values.OrdValue()).Utf8ToString());
        AssertEquals(2, values.NextDoc());
        AssertEquals("zzz", values.LookupOrd(values.OrdValue()).Utf8ToString());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBasicMultiValuedString()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedSetSortField("foo", false));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 3));
        doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("zzz")));
        w.AddDocument(doc);
        // so we get more than one segment, so that forceMerge actually does merge, since we only get a
        // sorted segment by merging:
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 1));
        doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("aaa")));
        doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("zzz")));
        doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("bcg")));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 2));
        doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("mmm")));
        doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("pppp")));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        NumericDocValues values = leaf.GetNumericDocValues("id");
        AssertEquals(0, values.NextDoc());
        AssertEquals(1L, values.LongValue());
        AssertEquals(1, values.NextDoc());
        AssertEquals(2L, values.LongValue());
        AssertEquals(2, values.NextDoc());
        AssertEquals(3L, values.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingStringFirst()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortField("foo", SortField.Type.STRING, reverse, SortField.STRING_FIRST);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new SortedDocValuesField("foo", NewBytesRef("zzz")));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            w.AddDocument(new Lucene.Documents.Document());
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new SortedDocValuesField("foo", NewBytesRef("mmm")));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            SortedDocValues values = leaf.GetSortedDocValues("foo");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals("zzz", values.LookupOrd(values.OrdValue()).Utf8ToString());
                AssertEquals(1, values.NextDoc());
                AssertEquals("mmm", values.LookupOrd(values.OrdValue()).Utf8ToString());
            }
            else
            {
                // docID 0 is missing:
                AssertEquals(1, values.NextDoc());
                AssertEquals("mmm", values.LookupOrd(values.OrdValue()).Utf8ToString());
                AssertEquals(2, values.NextDoc());
                AssertEquals("zzz", values.LookupOrd(values.OrdValue()).Utf8ToString());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingMultiValuedStringFirst()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortedSetSortField("foo", reverse, SortedSetSelector.Type.MIN, SortField.STRING_FIRST);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 3));
            doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("zzz")));
            doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("zzza")));
            doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("zzzd")));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 1));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 2));
            doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("mmm")));
            doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("nnnn")));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("id");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(3L, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2L, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(1L, values.LongValue());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(1L, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2L, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(3L, values.LongValue());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingStringLast()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortField("foo", SortField.Type.STRING, reverse, SortField.STRING_LAST);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new SortedDocValuesField("foo", NewBytesRef("zzz")));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            w.AddDocument(new Lucene.Documents.Document());
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new SortedDocValuesField("foo", NewBytesRef("mmm")));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            SortedDocValues values = leaf.GetSortedDocValues("foo");
            if (reverse)
            {
                AssertEquals(1, values.NextDoc());
                AssertEquals("zzz", values.LookupOrd(values.OrdValue()).Utf8ToString());
                AssertEquals(2, values.NextDoc());
                AssertEquals("mmm", values.LookupOrd(values.OrdValue()).Utf8ToString());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals("mmm", values.LookupOrd(values.OrdValue()).Utf8ToString());
                AssertEquals(1, values.NextDoc());
                AssertEquals("zzz", values.LookupOrd(values.OrdValue()).Utf8ToString());
            }

            AssertEquals(NO_MORE_DOCS, values.NextDoc());
            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingMultiValuedStringLast()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortedSetSortField("foo", reverse, SortedSetSelector.Type.MIN, SortField.STRING_LAST);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 2));
            doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("zzz")));
            doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("zzzd")));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 3));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 1));
            doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("mmm")));
            doc.Add(new SortedSetDocValuesField("foo", NewBytesRef("ppp")));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("id");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(3L, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2L, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(1L, values.LongValue());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(1L, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2L, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(3L, values.LongValue());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestBasicLong()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortField("foo", SortField.Type.LONG));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("foo", 18));
        w.AddDocument(doc);
        // so we get more than one segment, so that forceMerge actually does merge, since we only get a
        // sorted segment by merging:
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("foo", -1));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("foo", 7));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        NumericDocValues values = leaf.GetNumericDocValues("foo");
        AssertEquals(0, values.NextDoc());
        AssertEquals(-1, values.LongValue());
        AssertEquals(1, values.NextDoc());
        AssertEquals(7, values.LongValue());
        AssertEquals(2, values.NextDoc());
        AssertEquals(18, values.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBasicMultiValuedLong()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField("foo", SortField.Type.LONG));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 3));
        doc.Add(new SortedNumericDocValuesField("foo", 18));
        doc.Add(new SortedNumericDocValuesField("foo", 35));
        w.AddDocument(doc);
        // so we get more than one segment, so that forceMerge actually does merge, since we only get a
        // sorted segment by merging:
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 1));
        doc.Add(new SortedNumericDocValuesField("foo", -1));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 2));
        doc.Add(new SortedNumericDocValuesField("foo", 7));
        doc.Add(new SortedNumericDocValuesField("foo", 22));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        NumericDocValues values = leaf.GetNumericDocValues("id");
        AssertEquals(0, values.NextDoc());
        AssertEquals(1, values.LongValue());
        AssertEquals(1, values.NextDoc());
        AssertEquals(2, values.LongValue());
        AssertEquals(2, values.NextDoc());
        AssertEquals(3, values.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingLongFirst()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortField("foo", SortField.Type.LONG, reverse, long.MinValue);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("foo", 18));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            w.AddDocument(new Lucene.Documents.Document());
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("foo", 7));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("foo");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(18, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(7, values.LongValue());
            }
            else
            {
                // docID 0 has no value
                AssertEquals(1, values.NextDoc());
                AssertEquals(7, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(18, values.LongValue());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingMultiValuedLongFirst()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortedNumericSortField("foo", SortField.Type.LONG, reverse, SortedNumericSelector.Type.MIN, long.MinValue);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 3));
            doc.Add(new SortedNumericDocValuesField("foo", 18));
            doc.Add(new SortedNumericDocValuesField("foo", 27));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 1));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 2));
            doc.Add(new SortedNumericDocValuesField("foo", 7));
            doc.Add(new SortedNumericDocValuesField("foo", 24));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("id");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(3, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(1, values.LongValue());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(1, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(3, values.LongValue());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingLongLast()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortField("foo", SortField.Type.LONG, reverse, long.MaxValue);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("foo", 18));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            w.AddDocument(new Lucene.Documents.Document());
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("foo", 7));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("foo");
            if (reverse)
            {
                // docID 0 is missing
                AssertEquals(1, values.NextDoc());
                AssertEquals(18, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(7, values.LongValue());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(7, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(18, values.LongValue());
            }

            AssertEquals(NO_MORE_DOCS, values.NextDoc());
            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingMultiValuedLongLast()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortedNumericSortField("foo", SortField.Type.LONG, reverse, SortedNumericSelector.Type.MIN, long.MaxValue);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 2));
            doc.Add(new SortedNumericDocValuesField("foo", 18));
            doc.Add(new SortedNumericDocValuesField("foo", 65));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 3));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 1));
            doc.Add(new SortedNumericDocValuesField("foo", 7));
            doc.Add(new SortedNumericDocValuesField("foo", 34));
            doc.Add(new SortedNumericDocValuesField("foo", 74));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("id");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(3, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(1, values.LongValue());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(1, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(3, values.LongValue());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestBasicInt()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortField("foo", SortField.Type.INT));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("foo", 18));
        w.AddDocument(doc);
        // so we get more than one segment, so that forceMerge actually does merge, since we only get a
        // sorted segment by merging:
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("foo", -1));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("foo", 7));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        NumericDocValues values = leaf.GetNumericDocValues("foo");
        AssertEquals(0, values.NextDoc());
        AssertEquals(-1, values.LongValue());
        AssertEquals(1, values.NextDoc());
        AssertEquals(7, values.LongValue());
        AssertEquals(2, values.NextDoc());
        AssertEquals(18, values.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBasicMultiValuedInt()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField("foo", SortField.Type.INT));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 3));
        doc.Add(new SortedNumericDocValuesField("foo", 18));
        doc.Add(new SortedNumericDocValuesField("foo", 34));
        w.AddDocument(doc);
        // so we get more than one segment, so that forceMerge actually does merge, since we only get a
        // sorted segment by merging:
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 1));
        doc.Add(new SortedNumericDocValuesField("foo", -1));
        doc.Add(new SortedNumericDocValuesField("foo", 34));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 2));
        doc.Add(new SortedNumericDocValuesField("foo", 7));
        doc.Add(new SortedNumericDocValuesField("foo", 22));
        doc.Add(new SortedNumericDocValuesField("foo", 27));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        NumericDocValues values = leaf.GetNumericDocValues("id");
        AssertEquals(0, values.NextDoc());
        AssertEquals(1, values.LongValue());
        AssertEquals(1, values.NextDoc());
        AssertEquals(2, values.LongValue());
        AssertEquals(2, values.NextDoc());
        AssertEquals(3, values.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingIntFirst()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortField("foo", SortField.Type.INT, reverse, int.MinValue);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("foo", 18));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            w.AddDocument(new Lucene.Documents.Document());
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("foo", 7));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("foo");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(18, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(7, values.LongValue());
            }
            else
            {
                AssertEquals(1, values.NextDoc());
                AssertEquals(7, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(18, values.LongValue());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingMultiValuedIntFirst()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortedNumericSortField("foo", SortField.Type.INT, reverse, SortedNumericSelector.Type.MIN, int.MinValue);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 3));
            doc.Add(new SortedNumericDocValuesField("foo", 18));
            doc.Add(new SortedNumericDocValuesField("foo", 187667));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 1));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 2));
            doc.Add(new SortedNumericDocValuesField("foo", 7));
            doc.Add(new SortedNumericDocValuesField("foo", 34));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("id");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(3, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(1, values.LongValue());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(1, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(3, values.LongValue());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingIntLast()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortField("foo", SortField.Type.INT, reverse, int.MaxValue);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("foo", 18));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            w.AddDocument(new Lucene.Documents.Document());
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("foo", 7));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("foo");
            if (reverse)
            {
                // docID 0 is missing
                AssertEquals(1, values.NextDoc());
                AssertEquals(18, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(7, values.LongValue());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(7, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(18, values.LongValue());
            }

            AssertEquals(NO_MORE_DOCS, values.NextDoc());
            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingMultiValuedIntLast()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortedNumericSortField("foo", SortField.Type.INT, reverse, SortedNumericSelector.Type.MIN, int.MaxValue);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 2));
            doc.Add(new SortedNumericDocValuesField("foo", 18));
            doc.Add(new SortedNumericDocValuesField("foo", 6372));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 3));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 1));
            doc.Add(new SortedNumericDocValuesField("foo", 7));
            doc.Add(new SortedNumericDocValuesField("foo", 8));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("id");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(3, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(1, values.LongValue());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(1, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(3, values.LongValue());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestBasicDouble()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortField("foo", SortField.Type.DOUBLE));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new DoubleDocValuesField("foo", 18.0));
        w.AddDocument(doc);
        // so we get more than one segment, so that forceMerge actually does merge, since we only get a
        // sorted segment by merging:
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new DoubleDocValuesField("foo", -1.0));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new DoubleDocValuesField("foo", 7.0));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        NumericDocValues values = leaf.GetNumericDocValues("foo");
        AssertEquals(0, values.NextDoc());
        AssertEquals(-1.0, BitConverter.Int64BitsToDouble(values.LongValue()), 0.0);
        AssertEquals(1, values.NextDoc());
        AssertEquals(7.0, BitConverter.Int64BitsToDouble(values.LongValue()), 0.0);
        AssertEquals(2, values.NextDoc());
        AssertEquals(18.0, BitConverter.Int64BitsToDouble(values.LongValue()), 0.0);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBasicMultiValuedDouble()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField("foo", SortField.Type.DOUBLE));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 3));
        doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(7.54)));
        doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(27.0)));
        w.AddDocument(doc);
        // so we get more than one segment, so that forceMerge actually does merge, since we only get a
        // sorted segment by merging:
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 1));
        doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(-1.0)));
        doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(0.0)));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 2));
        doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(7.0)));
        doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(7.67)));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        NumericDocValues values = leaf.GetNumericDocValues("id");
        AssertEquals(0, values.NextDoc());
        AssertEquals(1, values.LongValue());
        AssertEquals(1, values.NextDoc());
        AssertEquals(2, values.LongValue());
        AssertEquals(2, values.NextDoc());
        AssertEquals(3, values.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingDoubleFirst()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortField("foo", SortField.Type.DOUBLE, reverse, double.NegativeInfinity);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new DoubleDocValuesField("foo", 18.0));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            w.AddDocument(new Lucene.Documents.Document());
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new DoubleDocValuesField("foo", 7.0));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("foo");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(18.0, BitConverter.Int64BitsToDouble(values.LongValue()), 0.0);
                AssertEquals(1, values.NextDoc());
                AssertEquals(7.0, BitConverter.Int64BitsToDouble(values.LongValue()), 0.0);
            }
            else
            {
                AssertEquals(1, values.NextDoc());
                AssertEquals(7.0, BitConverter.Int64BitsToDouble(values.LongValue()), 0.0);
                AssertEquals(2, values.NextDoc());
                AssertEquals(18.0, BitConverter.Int64BitsToDouble(values.LongValue()), 0.0);
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingMultiValuedDoubleFirst()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortedNumericSortField("foo", SortField.Type.DOUBLE, reverse, SortedNumericSelector.Type.MIN, double.NegativeInfinity);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 3));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(18.0)));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(18.76)));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 1));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 2));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(7.0)));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(70.0)));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("id");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(3, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(1, values.LongValue());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(1, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(3, values.LongValue());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingDoubleLast()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortField("foo", SortField.Type.DOUBLE, reverse, double.PositiveInfinity);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new DoubleDocValuesField("foo", 18.0));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            w.AddDocument(new Lucene.Documents.Document());
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new DoubleDocValuesField("foo", 7.0));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("foo");
            if (reverse)
            {
                AssertEquals(1, values.NextDoc());
                AssertEquals(18.0, BitConverter.Int64BitsToDouble(values.LongValue()), 0.0);
                AssertEquals(2, values.NextDoc());
                AssertEquals(7.0, BitConverter.Int64BitsToDouble(values.LongValue()), 0.0);
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(7.0, BitConverter.Int64BitsToDouble(values.LongValue()), 0.0);
                AssertEquals(1, values.NextDoc());
                AssertEquals(18.0, BitConverter.Int64BitsToDouble(values.LongValue()), 0.0);
            }

            AssertEquals(NO_MORE_DOCS, values.NextDoc());
            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingMultiValuedDoubleLast()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortedNumericSortField("foo", SortField.Type.DOUBLE, reverse, SortedNumericSelector.Type.MIN, double.PositiveInfinity);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 2));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(18.0)));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(8262.0)));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 3));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 1));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(7.0)));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.DoubleToSortableLong(7.87)));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("id");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(3, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(1, values.LongValue());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(1, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(3, values.LongValue());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestBasicFloat()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortField("foo", SortField.Type.FLOAT));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new FloatDocValuesField("foo", 18.0F));
        w.AddDocument(doc);
        // so we get more than one segment, so that forceMerge actually does merge, since we only get a
        // sorted segment by merging:
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new FloatDocValuesField("foo", -1.0F));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new FloatDocValuesField("foo", 7.0F));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        NumericDocValues values = leaf.GetNumericDocValues("foo");
        AssertEquals(0, values.NextDoc());
        AssertEquals(-1.0F, FloatUtils.IntBitsToFloat((int)(values.LongValue())), 0.0F);
        AssertEquals(1, values.NextDoc());
        AssertEquals(7.0F, FloatUtils.IntBitsToFloat((int)(values.LongValue())), 0.0F);
        AssertEquals(2, values.NextDoc());
        AssertEquals(18.0F, FloatUtils.IntBitsToFloat((int)(values.LongValue())), 0.0F);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBasicMultiValuedFloat()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField("foo", SortField.Type.FLOAT));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 3));
        doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(18.0F)));
        doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(29.0F)));
        w.AddDocument(doc);
        // so we get more than one segment, so that forceMerge actually does merge, since we only get a
        // sorted segment by merging:
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 1));
        doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(-1.0F)));
        doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(34.0F)));
        w.AddDocument(doc);
        w.Commit();
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("id", 2));
        doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(7.0F)));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        NumericDocValues values = leaf.GetNumericDocValues("id");
        AssertEquals(0, values.NextDoc());
        AssertEquals(1, values.LongValue());
        AssertEquals(1, values.NextDoc());
        AssertEquals(2, values.LongValue());
        AssertEquals(2, values.NextDoc());
        AssertEquals(3, values.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingFloatFirst()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortField("foo", SortField.Type.FLOAT, reverse, Float.NEGATIVE_INFINITY);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new FloatDocValuesField("foo", 18.0F));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            w.AddDocument(new Lucene.Documents.Document());
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new FloatDocValuesField("foo", 7.0F));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("foo");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(18.0F, FloatUtils.IntBitsToFloat((int)(values.LongValue())), 0.0F);
                AssertEquals(1, values.NextDoc());
                AssertEquals(7.0F, FloatUtils.IntBitsToFloat((int)(values.LongValue())), 0.0F);
            }
            else
            {
                AssertEquals(1, values.NextDoc());
                AssertEquals(7.0F, FloatUtils.IntBitsToFloat((int)(values.LongValue())), 0.0F);
                AssertEquals(2, values.NextDoc());
                AssertEquals(18.0F, FloatUtils.IntBitsToFloat((int)(values.LongValue())), 0.0F);
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingMultiValuedFloatFirst()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortedNumericSortField("foo", SortField.Type.FLOAT, reverse, SortedNumericSelector.Type.MIN, Float.NEGATIVE_INFINITY);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 3));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(18.0F)));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(726.0F)));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 1));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 2));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(7.0F)));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(18.0F)));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("id");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(3, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(1, values.LongValue());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(1, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(3, values.LongValue());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingFloatLast()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortField("foo", SortField.Type.FLOAT, reverse, Float.POSITIVE_INFINITY);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new FloatDocValuesField("foo", 18.0F));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            w.AddDocument(new Lucene.Documents.Document());
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new FloatDocValuesField("foo", 7.0F));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("foo");
            if (reverse)
            {
                AssertEquals(1, values.NextDoc());
                AssertEquals(18.0F, FloatUtils.IntBitsToFloat((int)(values.LongValue())), 0.0F);
                AssertEquals(2, values.NextDoc());
                AssertEquals(7.0F, FloatUtils.IntBitsToFloat((int)(values.LongValue())), 0.0F);
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(7.0F, FloatUtils.IntBitsToFloat((int)(values.LongValue())), 0.0F);
                AssertEquals(1, values.NextDoc());
                AssertEquals(18.0F, FloatUtils.IntBitsToFloat((int)(values.LongValue())), 0.0F);
            }

            AssertEquals(NO_MORE_DOCS, values.NextDoc());
            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestMissingMultiValuedFloatLast()
    {
        foreach (bool reverse in new bool[]
        {
            true,
            false
        }

        )
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            SortField sortField = new SortedNumericSortField("foo", SortField.Type.FLOAT, reverse, SortedNumericSelector.Type.MIN, Float.POSITIVE_INFINITY);
            Sort indexSort = new Sort(sortField);
            iwc.SetIndexSort(indexSort);
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 2));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(726.0F)));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(18.0F)));
            w.AddDocument(doc);
            // so we get more than one segment, so that forceMerge actually does merge, since we only get
            // a sorted segment by merging:
            w.Commit();
            // missing
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 3));
            w.AddDocument(doc);
            w.Commit();
            doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("id", 1));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(12.67F)));
            doc.Add(new SortedNumericDocValuesField("foo", NumericUtils.FloatToSortableInt(7.0F)));
            w.AddDocument(doc);
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            LeafReader leaf = GetOnlyLeafReader(r);
            AssertEquals(3, leaf.MaxDoc());
            NumericDocValues values = leaf.GetNumericDocValues("id");
            if (reverse)
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(3, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(1, values.LongValue());
            }
            else
            {
                AssertEquals(0, values.NextDoc());
                AssertEquals(1, values.LongValue());
                AssertEquals(1, values.NextDoc());
                AssertEquals(2, values.LongValue());
                AssertEquals(2, values.NextDoc());
                AssertEquals(3, values.LongValue());
            }

            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestRandom1()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortField("foo", SortField.Type.LONG));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        int numDocs = AtLeast(200);
        FixedBitSet deleted = new FixedBitSet(numDocs);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("foo", Random().NextInt(20)));
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
            doc.Add(new NumericDocValuesField("id", i));
            w.AddDocument(doc);
            if (Random().NextInt(5) == 0)
            {
                DirectoryReader.Open(w).Dispose();
            }
            else if (Random().NextInt(30) == 0)
            {
                w.ForceMerge(2);
            }
            else if (Random().NextInt(4) == 0)
            {
                int id = TestUtil.NextInt(Random(), 0, i);
                deleted.Set(id);
                w.DeleteDocuments(new Term("id", Convert.ToString(id)));
            }
        }

        // Check that segments are sorted
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            SegmentReader leaf = (SegmentReader)(ctx.Reader());
            Lucene.Index.SegmentInfo info = leaf.GetSegmentInfo().info;
            switch (info.GetDiagnostics()[IndexWriter.SOURCE])
            {
                case IndexWriter.SOURCE_FLUSH:
                case IndexWriter.SOURCE_MERGE:
                    AssertEquals(indexSort, info.GetIndexSort());
                    NumericDocValues values = leaf.GetNumericDocValues("foo");
                    long previous = long.MinValue;
                    for (int i = 0; i < leaf.MaxDoc(); ++i)
                    {
                        AssertEquals(i, values.NextDoc());
                        long value = values.LongValue();
                        AssertTrue(value >= previous);
                        previous = value;
                    }

                    break;
                default:
                    Fail();
                    break;
            }
        }

        // Now check that the index is consistent
        IndexSearcher searcher = NewSearcher(reader);
        StoredFields storedFields = reader.StoredFields();
        for (int i = 0; i < numDocs; ++i)
        {
            TermQuery termQuery = new TermQuery(new Term("id", Convert.ToString(i)));
            TopDocs topDocs = searcher.Search(termQuery, 1);
            if (deleted[i])
            {
                AssertEquals(0, topDocs.totalHits.value);
            }
            else
            {
                AssertEquals(1, topDocs.totalHits.value);
                NumericDocValues values = MultiDocValues.GetNumericValues(reader, "id");
                AssertEquals(topDocs.scoreDocs[0].doc, values.Advance(topDocs.scoreDocs[0].doc));
                AssertEquals(i, values.LongValue());
                Lucene.Documents.Document document = storedFields.Document(topDocs.scoreDocs[0].doc);
                AssertEquals(Convert.ToString(i), document["id"]);
            }
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultiValuedRandom1()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortedNumericSortField("foo", SortField.Type.LONG));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        int numDocs = AtLeast(200);
        FixedBitSet deleted = new FixedBitSet(numDocs);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            int num = Random().NextInt(10);
            for (int j = 0; j < num; j++)
            {
                doc.Add(new SortedNumericDocValuesField("foo", Random().NextInt(2000)));
            }

            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
            doc.Add(new NumericDocValuesField("id", i));
            w.AddDocument(doc);
            if (Random().NextInt(5) == 0)
            {
                DirectoryReader.Open(w).Dispose();
            }
            else if (Random().NextInt(30) == 0)
            {
                w.ForceMerge(2);
            }
            else if (Random().NextInt(4) == 0)
            {
                int id = TestUtil.NextInt(Random(), 0, i);
                deleted.Set(id);
                w.DeleteDocuments(new Term("id", Convert.ToString(id)));
            }
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        // Now check that the index is consistent
        IndexSearcher searcher = NewSearcher(reader);
        StoredFields storedFields = reader.StoredFields();
        for (int i = 0; i < numDocs; ++i)
        {
            TermQuery termQuery = new TermQuery(new Term("id", Convert.ToString(i)));
            TopDocs topDocs = searcher.Search(termQuery, 1);
            if (deleted[i])
            {
                AssertEquals(0, topDocs.totalHits.value);
            }
            else
            {
                AssertEquals(1, topDocs.totalHits.value);
                NumericDocValues values = MultiDocValues.GetNumericValues(reader, "id");
                AssertEquals(topDocs.scoreDocs[0].doc, values.Advance(topDocs.scoreDocs[0].doc));
                AssertEquals(i, values.LongValue());
                Lucene.Documents.Document document = storedFields.Document(topDocs.scoreDocs[0].doc);
                AssertEquals(Convert.ToString(i), document["id"]);
            }
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    internal class UpdateRunnable/* : Runnable*/
    {
        private readonly int numDocs;
        private readonly Random random;
        private readonly AtomicInt32 updateCount;
        private readonly Lucene.Index.IndexWriter w;
        private readonly Dictionary<int, long> values;
        private readonly CountDownLatch latch;
        internal UpdateRunnable(int numDocs, Random random, CountDownLatch latch, AtomicInt32 updateCount, Lucene.Index.IndexWriter w, Dictionary<int, long> values)
        {
            this.numDocs = numDocs;
            this.random = random;
            this.latch = latch;
            this.updateCount = updateCount;
            this.w = w;
            this.values = values;
        }

        public virtual void Run()
        {
            try
            {
                latch.Await();
                while (updateCount.DecrementAndGet() >= 0)
                {
                    int id = random.NextInt(numDocs);
                    long value = random.NextInt(20);
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    doc.Add(new StringField("id", Convert.ToString(id), Field.Store.NO));
                    doc.Add(new NumericDocValuesField("foo", value));
                    lock (values)
                    {
                        w.UpdateDocument(new Term("id", Convert.ToString(id)), doc);
                        values.Put(id, value);
                    }

                    switch (random.NextInt(10))
                    {
                        case 0:
                        case 1:
                            // reopen
                            DirectoryReader.Open(w).Dispose();
                            break;
                        case 2:
                            w.ForceMerge(3);
                            break;
                    }
                }
            }
            catch (System.IO.IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new Exception(nameof(System.Threading.ThreadInterruptedException), e);
            }
        }
    }

    // There is tricky logic to resolve deletes that happened while merging
    public virtual void TestConcurrentUpdates()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortField("foo", SortField.Type.LONG));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Dictionary<int, long> values = new Dictionary<int, long>();
        int numDocs = AtLeast(100);
        ThreadWrapper[] threads = new ThreadWrapper[2];
        AtomicInt32 updateCount = new AtomicInt32(AtLeast(1000));
        CountDownLatch latch = new CountDownLatch(1);
        for (int i = 0; i < threads.Length; ++i)
        {
            Random r = new Random(Random().NextInt());
            threads[i] = new ThreadWrapper(new UpdateRunnable(numDocs, r, latch, updateCount, w, values).Run);
        }

        foreach (ThreadWrapper thread in threads)
        {
            thread.Start();
        }

        latch.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        w.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        IndexSearcher searcher = NewSearcher(reader);
        for (int i = 0; i < numDocs; ++i)
        {
            TopDocs topDocs = searcher.Search(new TermQuery(new Term("id", Convert.ToString(i))), 1);
            if (values.ContainsKey(i) == false)
            {
                AssertEquals(0, topDocs.totalHits.value);
            }
            else
            {
                AssertEquals(1, topDocs.totalHits.value);
                NumericDocValues dvs = MultiDocValues.GetNumericValues(reader, "foo");
                int docID = topDocs.scoreDocs[0].doc;
                AssertEquals(docID, dvs.Advance(docID));
                AssertEquals(values[i], dvs.LongValue());
            }
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // docvalues fields involved in the index sort cannot be updated
    public virtual void TestBadDVUpdate()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortField("foo", SortField.Type.LONG));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new StringField("id", NewBytesRef("0"), Field.Store.NO));
        doc.Add(new NumericDocValuesField("foo", Random().NextInt()));
        w.AddDocument(doc);
        w.Commit();
        ArgumentException exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.UpdateDocValues(new Term("id", "0"), new NumericDocValuesField("foo", -1))));
        AssertEquals(exc.GetMessage(), "cannot update docvalues field involved in the index sort, field=foo, sort=<long: \"foo\">");
        exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.UpdateNumericDocValue(new Term("id", "0"), "foo", -1)));
        AssertEquals(exc.GetMessage(), "cannot update docvalues field involved in the index sort, field=foo, sort=<long: \"foo\">");
        exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.UpdateBinaryDocValue(new Term("id", "0"), "foo", NewBytesRef("bar")));
        AssertEquals(exc.GetMessage(), "cannot update docvalues field involved in the index sort, field=foo, sort=<long: \"foo\">");
        exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.UpdateSortedNumericDocValue(new Term("id", "0"), "foo", -1));
        AssertEquals(exc.GetMessage(), "cannot update docvalues field involved in the index sort, field=foo, sort=<long: \"foo\">");
        w.Dispose();
        dir.Dispose();
    }

    // the segments stay sorted even if a later writer is opened without the index sort
    public virtual void TestBadDVUpdateWithoutIndexSort()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetIndexSort(new Sort(new SortField("foo", SortField.Type.LONG)));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new StringField("id", NewBytesRef("0"), Field.Store.NO));
        doc.Add(new NumericDocValuesField("foo", Random().NextInt()));
        w.AddDocument(doc);
        w.Dispose();

        Lucene.Index.IndexWriter unsorted = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        string message = "cannot update docvalues field involved in the index sort, field=foo, sort=<long: \"foo\">";
        ArgumentException exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => unsorted.UpdateNumericDocValue(new Term("id", "0"), "foo", -1));
        AssertEquals(message, exc.GetMessage());
        exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => unsorted.UpdateDocValues(new Term("id", "0"), new NumericDocValuesField("foo", -1)));
        AssertEquals(message, exc.GetMessage());
        exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => unsorted.UpdateBinaryDocValue(new Term("id", "0"), "foo", NewBytesRef("bar")));
        AssertEquals(message, exc.GetMessage());
        exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => unsorted.UpdateSortedNumericDocValue(new Term("id", "0"), "foo", -1));
        AssertEquals(message, exc.GetMessage());
        unsorted.Dispose();
        dir.Dispose();
    }

    // sorted segments copied in by addIndexes keep their sort in a writer without an index sort
    public virtual void TestBadDVUpdateAfterAddIndexes()
    {
        Lucene.Store.Directory sortedDir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetIndexSort(new Sort(new SortField("foo", SortField.Type.LONG)));
        Lucene.Index.IndexWriter sorted = new Lucene.Index.IndexWriter(sortedDir, iwc);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new StringField("id", NewBytesRef("0"), Field.Store.NO));
        doc.Add(new NumericDocValuesField("foo", Random().NextInt()));
        sorted.AddDocument(doc);
        sorted.Dispose();

        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        w.AddIndexes(sortedDir);
        ArgumentException exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.UpdateNumericDocValue(new Term("id", "0"), "foo", -1));
        AssertEquals("cannot update docvalues field involved in the index sort, field=foo, sort=<long: \"foo\">", exc.GetMessage());
        w.Dispose();
        dir.Dispose();
        sortedDir.Dispose();
    }

    internal class DVUpdateRunnable/* : Runnable*/
    {
        private readonly int numDocs;
        private readonly Random random;
        private readonly AtomicInt32 updateCount;
        private readonly Lucene.Index.IndexWriter w;
        private readonly Dictionary<int, long> values;
        private readonly CountDownLatch latch;
        internal DVUpdateRunnable(int numDocs, Random random, CountDownLatch latch, AtomicInt32 updateCount, Lucene.Index.IndexWriter w, Dictionary<int, long> values)
        {
            this.numDocs = numDocs;
            this.random = random;
            this.latch = latch;
            this.updateCount = updateCount;
            this.w = w;
            this.values = values;
        }

        public virtual void Run()
        {
            try
            {
                latch.Await();
                while (updateCount.DecrementAndGet() >= 0)
                {
                    int id = random.NextInt(numDocs);
                    long value = random.NextInt(20);
                    lock (values)
                    {
                        w.UpdateDocValues(new Term("id", Convert.ToString(id)), new NumericDocValuesField("bar", value));
                        values.Put(id, value);
                    }

                    switch (random.NextInt(10))
                    {
                        case 0:
                        case 1:
                            // reopen
                            DirectoryReader.Open(w).Dispose();
                            break;
                        case 2:
                            w.ForceMerge(3);
                            break;
                    }
                }
            }
            catch (System.IO.IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                throw new Exception(nameof(System.Threading.ThreadInterruptedException), e);
            }
        }
    }

    // There is tricky logic to resolve dv updates that happened while merging
    public virtual void TestConcurrentDVUpdates()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Sort indexSort = new Sort(new SortField("foo", SortField.Type.LONG));
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Dictionary<int, long> values = new Dictionary<int, long>();
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
            doc.Add(new NumericDocValuesField("foo", Random().NextInt()));
            doc.Add(new NumericDocValuesField("bar", -1));
            w.AddDocument(doc);
            values.Put(i, -1L);
        }

        ThreadWrapper[] threads = new ThreadWrapper[2];
        AtomicInt32 updateCount = new AtomicInt32(AtLeast(1000));
        CountDownLatch latch = new CountDownLatch(1);
        for (int i = 0; i < threads.Length; ++i)
        {
            Random r = new Random(Random().NextInt());
            threads[i] = new ThreadWrapper(new DVUpdateRunnable(numDocs, r, latch, updateCount, w, values).Run);
        }

        foreach (ThreadWrapper thread in threads)
        {
            thread.Start();
        }

        latch.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        w.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        IndexSearcher searcher = NewSearcher(reader);
        for (int i = 0; i < numDocs; ++i)
        {
            TopDocs topDocs = searcher.Search(new TermQuery(new Term("id", Convert.ToString(i))), 1);
            AssertEquals(1, topDocs.totalHits.value);
            NumericDocValues dvs = MultiDocValues.GetNumericValues(reader, "bar");
            int hitDoc = topDocs.scoreDocs[0].doc;
            AssertEquals(hitDoc, dvs.Advance(hitDoc));
            AssertEquals(values[i], dvs.LongValue());
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBadAddIndexes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Sort indexSort = new Sort(new SortField("foo", SortField.Type.LONG));
        Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig();
        iwc1.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc1);
        w.AddDocument(new Lucene.Documents.Document());
        IList<Sort> indexSorts = Arrays.AsList(null, new Sort(new SortField("bar", SortField.Type.LONG)));
        foreach (Sort sort in indexSorts)
        {
            Lucene.Store.Directory dir2 = NewDirectory();
            Lucene.Index.IndexWriterConfig iwc2 = NewIndexWriterConfig();
            if (sort != null)
            {
                iwc2.SetIndexSort(sort);
            }

            Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, iwc2);
            w2.AddDocument(new Lucene.Documents.Document());
            IndexReader reader = DirectoryReader.Open(w2);
            w2.Dispose();
            ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddIndexes(dir2)));
            MatcherAssert.AssertThat(expected.GetMessage(), ContainsString("cannot change index sort"));
            CodecReader[] codecReaders = new CodecReader[reader.Leaves().Count];
            for (int i = 0; i < codecReaders.Length; ++i)
            {
                codecReaders[i] = (CodecReader)(reader.Leaves()[i].Reader());
            }

            expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddIndexes(codecReaders)));
            MatcherAssert.AssertThat(expected.GetMessage(), ContainsString("cannot change index sort"));
            reader.Dispose();
            dir2.Dispose();
        }

        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestAddIndexes(bool withDeletes, bool useReaders)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig();
        bool useParent = Rarely();
        if (useParent)
        {
            iwc1.SetParentField("___parent");
        }

        Sort indexSort = new Sort(new SortField("foo", SortField.Type.LONG), new SortField("bar", SortField.Type.LONG));
        iwc1.SetIndexSort(indexSort);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc1);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
            doc.Add(new NumericDocValuesField("foo", Random().NextInt(20)));
            doc.Add(new NumericDocValuesField("bar", Random().NextInt(20)));
            w.AddDocument(doc);
        }

        if (withDeletes)
        {
            for (int i = Random().NextInt(5); i < numDocs; i += TestUtil.NextInt(Random(), 1, 5))
            {
                w.DeleteDocuments(new Term("id", Convert.ToString(i)));
            }
        }

        if (Random().NextBoolean())
        {
            w.ForceMerge(1);
        }

        IndexReader reader = w.GetReader();
        w.Dispose();
        Lucene.Store.Directory dir2 = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        if (Random().NextBoolean())
        {
            // test congruent index sort
            iwc.SetIndexSort(new Sort(new SortField("foo", SortField.Type.LONG)));
        }
        else
        {
            iwc.SetIndexSort(indexSort);
        }

        if (useParent)
        {
            iwc.SetParentField("___parent");
        }

        Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, iwc);
        if (useReaders)
        {
            CodecReader[] codecReaders = new CodecReader[reader.Leaves().Count];
            for (int i = 0; i < codecReaders.Length; ++i)
            {
                codecReaders[i] = (CodecReader)(reader.Leaves()[i].Reader());
            }

            w2.AddIndexes(codecReaders);
        }
        else
        {
            w2.AddIndexes(dir);
        }

        IndexReader reader2 = DirectoryReader.Open(w2);
        IndexSearcher searcher = NewSearcher(reader);
        IndexSearcher searcher2 = NewSearcher(reader2);
        for (int i = 0; i < numDocs; ++i)
        {
            Query query = new TermQuery(new Term("id", Convert.ToString(i)));
            TopDocs topDocs = searcher.Search(query, 1);
            TopDocs topDocs2 = searcher2.Search(query, 1);
            AssertEquals(topDocs.totalHits.value, topDocs2.totalHits.value);
            if (topDocs.totalHits.value == 1)
            {
                NumericDocValues dvs1 = MultiDocValues.GetNumericValues(reader, "foo");
                int hitDoc1 = topDocs.scoreDocs[0].doc;
                AssertEquals(hitDoc1, dvs1.Advance(hitDoc1));
                long value1 = dvs1.LongValue();
                NumericDocValues dvs2 = MultiDocValues.GetNumericValues(reader2, "foo");
                int hitDoc2 = topDocs2.scoreDocs[0].doc;
                AssertEquals(hitDoc2, dvs2.Advance(hitDoc2));
                long value2 = dvs2.LongValue();
                AssertEquals(value1, value2);
            }
        }

        IOUtils.Dispose(reader, reader2, w2, dir, dir2);
    }

    public virtual void TestAddIndexes()
    {
        TestAddIndexes(false, true);
    }

    public virtual void TestAddIndexesWithDeletions()
    {
        TestAddIndexes(true, true);
    }

    public virtual void TestAddIndexesWithDirectory()
    {
        TestAddIndexes(false, false);
    }

    public virtual void TestAddIndexesWithDeletionsAndDirectory()
    {
        TestAddIndexes(true, false);
    }

    public virtual void TestBadSort()
    {
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => iwc.SetIndexSort(Sort.RELEVANCE)));
        AssertEquals("Cannot sort index with sort field <score>", expected.GetMessage());
    }

    // you can't change the index sort on an existing index:
    public virtual void TestIllegalChangeSort()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetIndexSort(new Sort(new SortField("foo", SortField.Type.LONG)));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        w.AddDocument(new Lucene.Documents.Document());
        DirectoryReader.Open(w).Dispose();
        w.AddDocument(new Lucene.Documents.Document());
        w.ForceMerge(1);
        w.Dispose();
        Lucene.Index.IndexWriterConfig iwc2 = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.SetIndexSort(new Sort(new SortField("bar", SortField.Type.LONG)));
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new Lucene.Index.IndexWriter(dir, iwc2)));
        string message = e.GetMessage();
        MatcherAssert.AssertThat(message, ContainsString("cannot change previous indexSort=<long: \"foo\">"));
        MatcherAssert.AssertThat(message, ContainsString("to new indexSort=<long: \"bar\">"));
        dir.Dispose();
    }

    internal sealed class NormsSimilarity : Similarity
    {
        private readonly Similarity @in;
        public NormsSimilarity(Similarity @in)
        {
            this.@in = @in;
        }

        public override long ComputeNorm(FieldInvertState state)
        {
            if (state.GetName().Equals("norms"))
            {
                return state.GetLength();
            }
            else
            {
                return @in.ComputeNorm(state);
            }
        }

        public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params Lucene.Search.TermStats[] termStats)
        {
            return @in.Scorer(boost, fieldStats, termStats);
        }
    }

    internal sealed class PositionsTokenStream : TokenStream
    {
        private readonly CharTermAttribute term;
        private readonly PayloadAttribute payload;
        private readonly OffsetAttribute offset;
        private int pos, off;
        public PositionsTokenStream()
        {
            term = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            payload = AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
            offset = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        }

        public override bool IncrementToken()
        {
            if (pos == 0)
            {
                return false;
            }

            ClearAttributes();
            term.Append("#all#");
            payload.SetPayload(NewBytesRef(Convert.ToString(pos)));
            offset.SetOffset(off, off);
            --pos;
            ++off;
            return true;
        }

        internal void SetId(int id)
        {
            pos = id / 10 + 1;
            off = 0;
        }
    }

    public virtual void TestRandom2()
    {
        int numDocs = AtLeast(100);
        FieldType POSITIONS_TYPE = new FieldType(TextField.TYPE_NOT_STORED);
        POSITIONS_TYPE.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        POSITIONS_TYPE.Freeze();
        FieldType TERM_VECTORS_TYPE = new FieldType(TextField.TYPE_NOT_STORED);
        TERM_VECTORS_TYPE.SetStoreTermVectors(true);
        TERM_VECTORS_TYPE.Freeze();
        Analyzer a = new AnonymousAnalyzer();
        IList<Lucene.Documents.Document> docs = new List<Lucene.Documents.Document>();
        for (int i = 0; i < numDocs; i++)
        {
            int id = i * 10;
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StringField("id", Convert.ToString(id), Field.Store.YES));
            doc.Add(new StringField("docs", "#all#", Field.Store.NO));
            PositionsTokenStream positions = new PositionsTokenStream();
            positions.SetId(id);
            doc.Add(new Lucene.Documents.Field("positions", positions, POSITIONS_TYPE));
            doc.Add(new NumericDocValuesField("numeric", id));
            string value = IntStream.Range(0, id).MapToObj(((_) => Convert.ToString(id))).Collect(Collectors.Joining(" "));
            TextField norms = new TextField("norms", value, Field.Store.NO);
            doc.Add(norms);
            doc.Add(new BinaryDocValuesField("binary", NewBytesRef(Convert.ToString(id))));
            doc.Add(new SortedDocValuesField("sorted", NewBytesRef(Convert.ToString(id))));
            doc.Add(new SortedSetDocValuesField("multi_valued_string", NewBytesRef(Convert.ToString(id))));
            doc.Add(new SortedSetDocValuesField("multi_valued_string", NewBytesRef(Convert.ToString(id + 1))));
            doc.Add(new SortedNumericDocValuesField("multi_valued_numeric", id));
            doc.Add(new SortedNumericDocValuesField("multi_valued_numeric", id + 1));
            doc.Add(new Lucene.Documents.Field("term_vectors", Convert.ToString(id), TERM_VECTORS_TYPE));
            byte[] bytes = new byte[4];
            NumericUtils.IntToSortableBytes(id, bytes, 0);
            doc.Add(new BinaryPoint("points", bytes));
            docs.Add(doc);
        }

        // Must use the same seed for both RandomIndexWriters so they behave identically
        int seed = Random().NextInt();
        // We add document already in ID order for the first writer:
        Lucene.Store.Directory dir1 = NewFSDirectory(CreateTempDir());
        Random random1 = new Random(seed);
        Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig(random1, a);
        // for testing norms field
        iwc1.SetSimilarity(new NormsSimilarity(iwc1.GetSimilarity()));
        // preserve docIDs
        iwc1.SetMergePolicy(NewLogMergePolicy());
        if (VERBOSE)
        {
            JavaSystem.@out.Println("TEST: now index pre-sorted");
        }

        RandomIndexWriter w1 = new RandomIndexWriter(random1, dir1, iwc1);
        foreach (Lucene.Documents.Document doc in docs)
        {
            ((PositionsTokenStream)(((Lucene.Documents.Field)(doc.GetField("positions"))).TokenStreamValue())).SetId(int.Parse(doc["id"]));
            w1.AddDocument(doc);
        }

        // We shuffle documents, but set index sort, for the second writer:
        Lucene.Store.Directory dir2 = NewFSDirectory(CreateTempDir());
        Random random2 = new Random(seed);
        Lucene.Index.IndexWriterConfig iwc2 = NewIndexWriterConfig(random2, a);
        // for testing norms field
        iwc2.SetSimilarity(new NormsSimilarity(iwc2.GetSimilarity()));
        Sort sort = new Sort(new SortField("numeric", SortField.Type.INT));
        iwc2.SetIndexSort(sort);
        Collections.Shuffle(docs, Random());
        if (VERBOSE)
        {
            JavaSystem.@out.Println("TEST: now index with index-time sorting");
        }

        RandomIndexWriter w2 = new RandomIndexWriter(random2, dir2, iwc2);
        int count = 0;
        int commitAtCount = TestUtil.NextInt(Random(), 1, numDocs - 1);
        foreach (Lucene.Documents.Document doc in docs)
        {
            ((PositionsTokenStream)(((Lucene.Documents.Field)(doc.GetField("positions"))).TokenStreamValue())).SetId(int.Parse(doc["id"]));
            if (count++ == commitAtCount)
            {
                // Ensure forceMerge really does merge
                w2.Commit();
            }

            w2.AddDocument(doc);
        }

        if (VERBOSE)
        {
            JavaSystem.@out.Println("TEST: now force merge");
        }

        w2.ForceMerge(1);
        Lucene.Index.DirectoryReader r1 = w1.GetReader();
        Lucene.Index.DirectoryReader r2 = w2.GetReader();
        if (VERBOSE)
        {
            JavaSystem.@out.Println("TEST: now compare r1=" + r1 + " r2=" + r2);
        }

        AssertEquals(sort, GetOnlyLeafReader(r2).GetMetaData().sort);
        AssertReaderEquals("left: sorted by hand; right: sorted by Lucene", r1, r2);
        IOUtils.Dispose(w1, w2, r1, r2, dir1, dir2);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer();
            return new TokenStreamComponents(tokenizer, tokenizer);
        }
    }

    private sealed class RandomDoc
    {
        public readonly int intValue;
        public readonly int[] intValues;
        public readonly long longValue;
        public readonly long[] longValues;
        public readonly float floatValue;
        public readonly float[] floatValues;
        public readonly double doubleValue;
        public readonly double[] doubleValues;
        public readonly byte[] bytesValue;
        public readonly byte[][] bytesValues;
        public RandomDoc(int id)
        {
            intValue = Random().NextInt();
            longValue = Random().NextLong();
            floatValue = Random().NextFloat();
            doubleValue = Random().NextDouble();
            bytesValue = new byte[TestUtil.NextInt(Random(), 1, 50)];
            Random().NextBytes(bytesValue);
            int numValues = Random().NextInt(10);
            intValues = new int[numValues];
            longValues = new long[numValues];
            floatValues = new float[numValues];
            doubleValues = new double[numValues];
            bytesValues = new byte[numValues][];
            for (int i = 0; i < numValues; i++)
            {
                intValues[i] = Random().NextInt();
                longValues[i] = Random().NextLong();
                floatValues[i] = Random().NextFloat();
                doubleValues[i] = Random().NextDouble();
                bytesValues[i] = new byte[TestUtil.NextInt(Random(), 1, 50)];
                Random().NextBytes(bytesValue);
            }
        }
    }

    private static SortField RandomIndexSortField()
    {
        bool reversed = Random().NextBoolean();
        return Random().NextInt(10) switch
        {
            0 => new SortField("int", SortField.Type.INT, reversed, Random().NextBoolean() ? Random().NextInt() : null),
            1 => new SortedNumericSortField("multi_valued_int", SortField.Type.INT, reversed, SortedNumericSelector.Type.MIN, Random().NextBoolean() ? Random().NextInt() : null),
            2 => new SortField("long", SortField.Type.LONG, reversed, Random().NextBoolean() ? Random().NextLong() : null),
            3 => new SortedNumericSortField("multi_valued_long", SortField.Type.LONG, reversed, SortedNumericSelector.Type.MIN, Random().NextBoolean() ? Random().NextLong() : null),
            4 => new SortField("float", SortField.Type.FLOAT, reversed, Random().NextBoolean() ? Random().NextFloat() : null),
            5 => new SortedNumericSortField("multi_valued_float", SortField.Type.FLOAT, reversed, SortedNumericSelector.Type.MIN, Random().NextBoolean() ? Random().NextFloat() : null),
            6 => new SortField("double", SortField.Type.DOUBLE, reversed, Random().NextBoolean() ? Random().NextDouble() : null),
            7 => new SortedNumericSortField("multi_valued_double", SortField.Type.DOUBLE, reversed, SortedNumericSelector.Type.MIN, Random().NextBoolean() ? Random().NextDouble() : null),
            8 => new SortField("bytes", SortField.Type.STRING, reversed, Random().NextBoolean() ? SortField.STRING_LAST : null),
            9 => new SortedSetSortField("multi_valued_bytes", reversed, SortedSetSelector.Type.MIN, Random().NextBoolean() ? SortField.STRING_LAST : null),
            _ => ((Func<SortField>)(() =>
            {
                Fail();
                return null;
            }))()
        };
    }

    private static Sort RandomSort()
    {
        // at least 2
        int numFields = TestUtil.NextInt(Random(), 2, 4);
        SortField[] sortFields = new SortField[numFields];
        for (int i = 0; i < numFields - 1; i++)
        {
            SortField sortField = RandomIndexSortField();
            sortFields[i] = sortField;
        }

        // tie-break by id:
        sortFields[numFields - 1] = new SortField("id", SortField.Type.INT);
        return new Sort(sortFields);
    }

    // pits index time sorting against query time sorting
    public virtual void TestRandom3()
    {
        int numDocs = AtLeast(1000);
        IList<RandomDoc> docs = new List<RandomDoc>();
        Sort sort = RandomSort();
        if (VERBOSE)
        {
            JavaSystem.@out.Println("TEST: numDocs=" + numDocs + " use sort=" + sort);
        }

        // no index sorting, all search-time sorting:
        Lucene.Store.Directory dir1 = NewFSDirectory(CreateTempDir());
        Lucene.Index.IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Lucene.Index.IndexWriter w1 = new Lucene.Index.IndexWriter(dir1, iwc1);
        // use index sorting:
        Lucene.Store.Directory dir2 = NewFSDirectory(CreateTempDir());
        Lucene.Index.IndexWriterConfig iwc2 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc2.SetIndexSort(sort);
        Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, iwc2);
        HashSet<int> toDelete = new HashSet<int>();
        double deleteChance = Random().NextDouble();
        for (int id = 0; id < numDocs; id++)
        {
            RandomDoc docValues = new RandomDoc(id);
            docs.Add(docValues);
            if (VERBOSE)
            {
                JavaSystem.@out.Println("TEST: doc id=" + id);
                JavaSystem.@out.Println("  int=" + docValues.intValue);
                JavaSystem.@out.Println("  long=" + docValues.longValue);
                JavaSystem.@out.Println("  float=" + docValues.floatValue);
                JavaSystem.@out.Println("  double=" + docValues.doubleValue);
                JavaSystem.@out.Println("  bytes=" + NewBytesRef(docValues.bytesValue));
                JavaSystem.@out.Println("  mvf=" + Arrays.ToString(docValues.floatValues));
            }

            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StringField("id", Convert.ToString(id), Field.Store.YES));
            doc.Add(new NumericDocValuesField("id", id));
            doc.Add(new NumericDocValuesField("int", docValues.intValue));
            doc.Add(new NumericDocValuesField("long", docValues.longValue));
            doc.Add(new DoubleDocValuesField("double", docValues.doubleValue));
            doc.Add(new FloatDocValuesField("float", docValues.floatValue));
            doc.Add(new SortedDocValuesField("bytes", NewBytesRef(docValues.bytesValue)));
            foreach (int value in docValues.intValues)
            {
                doc.Add(new SortedNumericDocValuesField("multi_valued_int", value));
            }

            foreach (long value in docValues.longValues)
            {
                doc.Add(new SortedNumericDocValuesField("multi_valued_long", value));
            }

            foreach (float value in docValues.floatValues)
            {
                doc.Add(new SortedNumericDocValuesField("multi_valued_float", NumericUtils.FloatToSortableInt(value)));
            }

            foreach (double value in docValues.doubleValues)
            {
                doc.Add(new SortedNumericDocValuesField("multi_valued_double", NumericUtils.DoubleToSortableLong(value)));
            }

            foreach (byte[] value in docValues.bytesValues)
            {
                doc.Add(new SortedSetDocValuesField("multi_valued_bytes", NewBytesRef(value)));
            }

            w1.AddDocument(doc);
            w2.AddDocument(doc);
            if (Random().NextDouble() < deleteChance)
            {
                toDelete.Add(id);
            }
        }

        foreach (int id in toDelete)
        {
            w1.DeleteDocuments(new Term("id", Convert.ToString(id)));
            w2.DeleteDocuments(new Term("id", Convert.ToString(id)));
        }

        Lucene.Index.DirectoryReader r1 = DirectoryReader.Open(w1);
        IndexSearcher s1 = NewSearcher(r1);
        if (Random().NextBoolean())
        {
            int maxSegmentCount = TestUtil.NextInt(Random(), 1, 5);
            if (VERBOSE)
            {
                JavaSystem.@out.Println("TEST: now forceMerge(" + maxSegmentCount + ")");
            }

            w2.ForceMerge(maxSegmentCount);
        }

        Lucene.Index.DirectoryReader r2 = DirectoryReader.Open(w2);
        IndexSearcher s2 = NewSearcher(r2);
        for (int iter = 0; iter < 100; iter++)
        {
            int numHits = TestUtil.NextInt(Random(), 1, numDocs);
            if (VERBOSE)
            {
                JavaSystem.@out.Println("TEST: iter=" + iter + " numHits=" + numHits);
            }

            TopDocs hits1 = s1.Search(MatchAllDocsQuery.INSTANCE, new TopFieldCollectorManager(sort, numHits, int.MaxValue));
            TopDocs hits2 = s2.Search(MatchAllDocsQuery.INSTANCE, new TopFieldCollectorManager(sort, numHits, 1));
            if (VERBOSE)
            {
                JavaSystem.@out.Println("  topDocs query-time sort: totalHits=" + hits1.totalHits.value);
                foreach (ScoreDoc scoreDoc in hits1.scoreDocs)
                {
                    JavaSystem.@out.Println("    " + scoreDoc.doc);
                }

                JavaSystem.@out.Println("  topDocs index-time sort: totalHits=" + hits2.totalHits.value);
                foreach (ScoreDoc scoreDoc in hits2.scoreDocs)
                {
                    JavaSystem.@out.Println("    " + scoreDoc.doc);
                }
            }

            AssertEquals(hits2.scoreDocs.Length, hits1.scoreDocs.Length);
            StoredFields storedFields1 = r1.StoredFields();
            StoredFields storedFields2 = r2.StoredFields();
            for (int i = 0; i < hits2.scoreDocs.Length; i++)
            {
                ScoreDoc hit1 = hits1.scoreDocs[i];
                ScoreDoc hit2 = hits2.scoreDocs[i];
                AssertEquals(storedFields1.Document(hit1.doc)["id"], storedFields2.Document(hit2.doc)["id"]);
                AssertArrayEquals(((FieldDoc)(hit1)).fields, ((FieldDoc)(hit2)).fields);
            }
        }

        IOUtils.Dispose(r1, r2, w1, w2, dir1, dir2);
    }

    public virtual void TestTieBreak()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetIndexSort(new Sort(new SortField("foo", SortField.Type.STRING)));
        iwc.SetMergePolicy(NewLogMergePolicy());
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        for (int id = 0; id < 1000; id++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new StoredField("id", id));
            string value;
            if (id < 500)
            {
                value = "bar2";
            }
            else
            {
                value = "bar1";
            }

            doc.Add(new SortedDocValuesField("foo", NewBytesRef(value)));
            w.AddDocument(doc);
            if (id == 500)
            {
                w.Commit();
            }
        }

        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        StoredFields storedFields = r.StoredFields();
        for (int docID = 0; docID < 1000; docID++)
        {
            int expectedID;
            if (docID < 500)
            {
                expectedID = 500 + docID;
            }
            else
            {
                expectedID = docID - 500;
            }

            AssertEquals(expectedID, storedFields.Document(docID).GetField("id").NumericValue().IntValue());
        }

        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestIndexSortWithSparseField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        SortField sortField = new SortField("dense_int", SortField.Type.INT, true);
        Sort indexSort = new Sort(sortField);
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Documents.Field textField = NewTextField("sparse_text", "", Field.Store.NO);
        for (int i = 0; i < 128; i++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            doc.Add(new NumericDocValuesField("dense_int", i));
            if (i < 64)
            {
                doc.Add(new NumericDocValuesField("sparse_int", i));
                doc.Add(new BinaryDocValuesField("sparse_binary", NewBytesRef(Convert.ToString(i))));
                textField.SetStringValue("foo");
                doc.Add(textField);
            }

            w.AddDocument(doc);
        }

        w.Commit();
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.Leaves().Count);
        LeafReader leafReader = r.Leaves()[0].Reader();
        NumericDocValues denseValues = leafReader.GetNumericDocValues("dense_int");
        NumericDocValues sparseValues = leafReader.GetNumericDocValues("sparse_int");
        BinaryDocValues sparseBinaryValues = leafReader.GetBinaryDocValues("sparse_binary");
        NumericDocValues normsValues = leafReader.GetNormValues("sparse_text");
        for (int docID = 0; docID < 128; docID++)
        {
            AssertTrue(denseValues.AdvanceExact(docID));
            AssertEquals(127 - docID, (int)(denseValues.LongValue()));
            if (docID >= 64)
            {
                AssertTrue(denseValues.AdvanceExact(docID));
                AssertTrue(sparseValues.AdvanceExact(docID));
                AssertTrue(sparseBinaryValues.AdvanceExact(docID));
                AssertTrue(normsValues.AdvanceExact(docID));
                AssertEquals(1, normsValues.LongValue());
                AssertEquals(127 - docID, (int)(sparseValues.LongValue()));
                AssertEquals(NewBytesRef(Convert.ToString(127 - docID)), sparseBinaryValues.BinaryValue());
            }
            else
            {
                AssertFalse(sparseBinaryValues.AdvanceExact(docID));
                AssertFalse(sparseValues.AdvanceExact(docID));
                AssertFalse(normsValues.AdvanceExact(docID));
            }
        }

        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestIndexSortOnSparseField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        SortField sortField = new SortField("sparse", SortField.Type.INT, false, int.MinValue);
        Sort indexSort = new Sort(sortField);
        iwc.SetIndexSort(indexSort);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 128; i++)
        {
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            if (i < 64)
            {
                doc.Add(new NumericDocValuesField("sparse", i));
            }

            w.AddDocument(doc);
        }

        w.Commit();
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.Leaves().Count);
        LeafReader leafReader = r.Leaves()[0].Reader();
        NumericDocValues sparseValues = leafReader.GetNumericDocValues("sparse");
        for (int docID = 0; docID < 128; docID++)
        {
            if (docID >= 64)
            {
                AssertTrue(sparseValues.AdvanceExact(docID));
                AssertEquals(docID - 64, (int)(sparseValues.LongValue()));
            }
            else
            {
                AssertFalse(sparseValues.AdvanceExact(docID));
            }
        }

        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestWrongSortFieldType()
    {
        Lucene.Store.Directory dir = NewDirectory();
        IList<Lucene.Documents.Field> dvs = new List<Lucene.Documents.Field>();
        dvs.Add(new SortedDocValuesField("field", NewBytesRef("")));
        dvs.Add(new SortedSetDocValuesField("field", NewBytesRef("")));
        dvs.Add(new NumericDocValuesField("field", 42));
        dvs.Add(new SortedNumericDocValuesField("field", 42));
        IList<SortField> sortFields = new List<SortField>();
        sortFields.Add(new SortField("field", SortField.Type.STRING));
        sortFields.Add(new SortedSetSortField("field", false));
        sortFields.Add(new SortField("field", SortField.Type.INT));
        sortFields.Add(new SortedNumericSortField("field", SortField.Type.INT));
        for (int i = 0; i < sortFields.Count; i++)
        {
            for (int j = 0; j < dvs.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }

                Sort indexSort = new Sort(sortFields[i]);
                Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
                iwc.SetIndexSort(indexSort);
                Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(dvs[j]);
                ArgumentException exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc)));
                MatcherAssert.AssertThat(exc.GetMessage(), ContainsString("expected field [field] to be "));
                doc.Clear();
                doc.Add(dvs[i]);
                w.AddDocument(doc);
                doc.Add(dvs[j]);
                exc = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc)));
                AssertEquals("Inconsistency of field data structures across documents for field [field] of doc [2]. doc values type: expected '" + dvs[i].FieldType().DocValuesType() + "', but it has '" + dvs[j].FieldType().DocValuesType() + "'.", exc.GetMessage());
                w.Rollback();
                IOUtils.Dispose(w);
            }
        }

        IOUtils.Dispose(dir);
    }

    public virtual void TestDeleteByTermOrQuery()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetIndexSort(new Sort(new SortField("numeric", SortField.Type.LONG)));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        int numDocs = Random().NextInt(2000) + 5;
        long[] expectedValues = new long[numDocs];
        for (int i = 0; i < numDocs; i++)
        {
            expectedValues[i] = Random().NextInt(int.MaxValue);
            doc.Clear();
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
            doc.Add(new NumericDocValuesField("numeric", expectedValues[i]));
            w.AddDocument(doc);
        }

        int numDeleted = Random().NextInt(numDocs) + 1;
        for (int i = 0; i < numDeleted; i++)
        {
            int idToDelete = Random().NextInt(numDocs);
            if (Random().NextBoolean())
            {
                w.DeleteDocuments(new TermQuery(new Term("id", Convert.ToString(idToDelete))));
            }
            else
            {
                w.DeleteDocuments(new Term("id", Convert.ToString(idToDelete)));
            }

            // force a reordering
            expectedValues[idToDelete] = -Random().NextInt(int.MaxValue);
            doc.Clear();
            doc.Add(new StringField("id", Convert.ToString(idToDelete), Field.Store.YES));
            doc.Add(new NumericDocValuesField("numeric", expectedValues[idToDelete]));
            w.AddDocument(doc);
        }

        int docCount = 0;
        using (IndexReader reader = DirectoryReader.Open(w))
        {
            foreach (LeafReaderContext leafCtx in reader.Leaves())
            {
                Bits liveDocs = leafCtx.Reader().GetLiveDocs();
                NumericDocValues values = leafCtx.Reader().GetNumericDocValues("numeric");
                if (values == null)
                {
                    continue;
                }

                StoredFields storedFields = leafCtx.Reader().StoredFields();
                for (int id = 0; id < leafCtx.Reader().MaxDoc(); id++)
                {
                    if (liveDocs != null && liveDocs[id] == false)
                    {
                        continue;
                    }

                    if (values.AdvanceExact(id) == false)
                    {
                        continue;
                    }

                    int globalId = int.Parse(storedFields.Document(id).GetField("id").StringValue());
                    AssertTrue(values.AdvanceExact(id));
                    AssertEquals(expectedValues[globalId], values.LongValue());
                    docCount++;
                }
            }

            AssertEquals(docCount, numDocs);
        }

        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortDocs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetIndexSort(new Sort(new SortField("sort", SortField.Type.LONG)));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        NumericDocValuesField sort = new NumericDocValuesField("sort", 0L);
        doc.Add(sort);
        StringField field = new StringField("field", "a", Field.Store.NO);
        doc.Add(field);
        w.AddDocument(doc);
        sort.SetLongValue(1);
        field.SetStringValue("b");
        w.AddDocument(doc);
        sort.SetLongValue(-1);
        field.SetStringValue("a");
        w.AddDocument(doc);
        sort.SetLongValue(2);
        field.SetStringValue("a");
        w.AddDocument(doc);
        sort.SetLongValue(3);
        field.SetStringValue("b");
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        w.Dispose();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        Lucene.Index.TermsEnum fieldTerms = leafReader.Terms("field").GetEnumerator();
        AssertEquals(new BytesRef("a"), fieldTerms.Next());
        PostingsEnum postings = fieldTerms.Postings(null, PostingsEnum.ALL);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(1, postings.NextDoc());
        AssertEquals(3, postings.NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        AssertEquals(new BytesRef("b"), fieldTerms.Next());
        postings = fieldTerms.Postings(postings, PostingsEnum.ALL);
        AssertEquals(2, postings.NextDoc());
        AssertEquals(4, postings.NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        AssertNull(fieldTerms.Next());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortDocsAndFreqs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetIndexSort(new Sort(new SortField("sort", SortField.Type.LONG)));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        FieldType ft = new FieldType();
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        ft.SetTokenized(false);
        ft.Freeze();
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", 0L));
        doc.Add(new Lucene.Documents.Field("field", "a", ft));
        doc.Add(new Lucene.Documents.Field("field", "a", ft));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", 1L));
        doc.Add(new Lucene.Documents.Field("field", "b", ft));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", -1L));
        doc.Add(new Lucene.Documents.Field("field", "a", ft));
        doc.Add(new Lucene.Documents.Field("field", "a", ft));
        doc.Add(new Lucene.Documents.Field("field", "a", ft));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", 2L));
        doc.Add(new Lucene.Documents.Field("field", "a", ft));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", 3L));
        doc.Add(new Lucene.Documents.Field("field", "b", ft));
        doc.Add(new Lucene.Documents.Field("field", "b", ft));
        doc.Add(new Lucene.Documents.Field("field", "b", ft));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        w.Dispose();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        Lucene.Index.TermsEnum fieldTerms = leafReader.Terms("field").GetEnumerator();
        AssertEquals(new BytesRef("a"), fieldTerms.Next());
        PostingsEnum postings = fieldTerms.Postings(null, PostingsEnum.ALL);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(3, postings.Freq());
        AssertEquals(1, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(3, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        AssertEquals(new BytesRef("b"), fieldTerms.Next());
        postings = fieldTerms.Postings(postings, PostingsEnum.ALL);
        AssertEquals(2, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(4, postings.NextDoc());
        AssertEquals(3, postings.Freq());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        AssertNull(fieldTerms.Next());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortDocsAndFreqsAndPositions()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        config.SetIndexSort(new Sort(new SortField("sort", SortField.Type.LONG)));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        FieldType ft = new FieldType();
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        ft.SetTokenized(true);
        ft.Freeze();
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", 0L));
        doc.Add(new Lucene.Documents.Field("field", "a a b", ft));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", 1L));
        doc.Add(new Lucene.Documents.Field("field", "b", ft));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", -1L));
        doc.Add(new Lucene.Documents.Field("field", "b a b b", ft));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", 2L));
        doc.Add(new Lucene.Documents.Field("field", "a", ft));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", 3L));
        doc.Add(new Lucene.Documents.Field("field", "b b", ft));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        w.Dispose();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        Lucene.Index.TermsEnum fieldTerms = leafReader.Terms("field").GetEnumerator();
        AssertEquals(new BytesRef("a"), fieldTerms.Next());
        PostingsEnum postings = fieldTerms.Postings(null, PostingsEnum.ALL);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(1, postings.NextPosition());
        AssertEquals(1, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(0, postings.NextPosition());
        AssertEquals(1, postings.NextPosition());
        AssertEquals(3, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(0, postings.NextPosition());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        AssertEquals(new BytesRef("b"), fieldTerms.Next());
        postings = fieldTerms.Postings(postings, PostingsEnum.ALL);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(3, postings.Freq());
        AssertEquals(0, postings.NextPosition());
        AssertEquals(2, postings.NextPosition());
        AssertEquals(3, postings.NextPosition());
        AssertEquals(1, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(2, postings.NextPosition());
        AssertEquals(2, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(0, postings.NextPosition());
        AssertEquals(4, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(0, postings.NextPosition());
        AssertEquals(1, postings.NextPosition());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        AssertNull(fieldTerms.Next());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortDocsAndFreqsAndPositionsAndOffsets()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        config.SetIndexSort(new Sort(new SortField("sort", SortField.Type.LONG)));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        FieldType ft = new FieldType();
        ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        ft.SetTokenized(true);
        ft.Freeze();
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", 0L));
        doc.Add(new Lucene.Documents.Field("field", "a a b", ft));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", 1L));
        doc.Add(new Lucene.Documents.Field("field", "b", ft));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", -1L));
        doc.Add(new Lucene.Documents.Field("field", "b a b b", ft));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", 2L));
        doc.Add(new Lucene.Documents.Field("field", "a", ft));
        w.AddDocument(doc);
        doc = new Lucene.Documents.Document();
        doc.Add(new NumericDocValuesField("sort", 3L));
        doc.Add(new Lucene.Documents.Field("field", "b b", ft));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w);
        w.Dispose();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        Lucene.Index.TermsEnum fieldTerms = leafReader.Terms("field").GetEnumerator();
        AssertEquals(new BytesRef("a"), fieldTerms.Next());
        PostingsEnum postings = fieldTerms.Postings(null, PostingsEnum.ALL);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(1, postings.NextPosition());
        AssertEquals(2, postings.StartOffset());
        AssertEquals(3, postings.EndOffset());
        AssertEquals(1, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(0, postings.NextPosition());
        AssertEquals(0, postings.StartOffset());
        AssertEquals(1, postings.EndOffset());
        AssertEquals(1, postings.NextPosition());
        AssertEquals(2, postings.StartOffset());
        AssertEquals(3, postings.EndOffset());
        AssertEquals(3, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(0, postings.NextPosition());
        AssertEquals(0, postings.StartOffset());
        AssertEquals(1, postings.EndOffset());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        AssertEquals(new BytesRef("b"), fieldTerms.Next());
        postings = fieldTerms.Postings(postings, PostingsEnum.ALL);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(3, postings.Freq());
        AssertEquals(0, postings.NextPosition());
        AssertEquals(0, postings.StartOffset());
        AssertEquals(1, postings.EndOffset());
        AssertEquals(2, postings.NextPosition());
        AssertEquals(4, postings.StartOffset());
        AssertEquals(5, postings.EndOffset());
        AssertEquals(3, postings.NextPosition());
        AssertEquals(6, postings.StartOffset());
        AssertEquals(7, postings.EndOffset());
        AssertEquals(1, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(2, postings.NextPosition());
        AssertEquals(4, postings.StartOffset());
        AssertEquals(5, postings.EndOffset());
        AssertEquals(2, postings.NextDoc());
        AssertEquals(1, postings.Freq());
        AssertEquals(0, postings.NextPosition());
        AssertEquals(0, postings.StartOffset());
        AssertEquals(1, postings.EndOffset());
        AssertEquals(4, postings.NextDoc());
        AssertEquals(2, postings.Freq());
        AssertEquals(0, postings.NextPosition());
        AssertEquals(0, postings.StartOffset());
        AssertEquals(1, postings.EndOffset());
        AssertEquals(1, postings.NextPosition());
        AssertEquals(2, postings.StartOffset());
        AssertEquals(3, postings.EndOffset());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
        AssertNull(fieldTerms.Next());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestParentFieldNotConfigured()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            Sort indexSort = new Sort(new SortField("foo", SortField.Type.INT));
            iwc.SetIndexSort(indexSort);
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc))
            {
                ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
                {
                    writer.AddDocuments(Arrays.AsList(new Lucene.Documents.Document(), new Lucene.Documents.Document()));
                }));
                AssertEquals("a parent field must be set in order to use document blocks with index sorting; see IndexWriterConfig#setParentField", ex.GetMessage());
            }
        }
    }

    public virtual void TestBlockContainsParentField()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            string parentField = "parent";
            iwc.SetParentField(parentField);
            Sort indexSort = new Sort(new SortField("foo", SortField.Type.INT));
            iwc.SetIndexSort(indexSort);
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc))
            {
                IList<Action> runnabels = Arrays.AsList((() =>
                {
                    ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
                    {
                        Lucene.Documents.Document doc = new Lucene.Documents.Document();
                        doc.Add(new NumericDocValuesField("parent", 0));
                        writer.AddDocuments(Arrays.AsList(doc, new Lucene.Documents.Document()));
                    }));
                    AssertEquals("\"parent\" is a reserved field and should not be added to any document", ex.GetMessage());
                }), (() =>
                {
                    ArgumentException ex = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
                    {
                        Lucene.Documents.Document doc = new Lucene.Documents.Document();
                        doc.Add(new NumericDocValuesField("parent", 0));
                        writer.AddDocuments(Arrays.AsList(new Lucene.Documents.Document(), doc));
                    }));
                    AssertEquals("\"parent\" is a reserved field and should not be added to any document", ex.GetMessage());
                }));
                Collections.Shuffle(runnabels, Random());
                foreach (Action runnable in runnabels)
                {
                    runnable();
                }
            }
        }
    }

    public virtual void TestIndexSortWithBlocks()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            AssertingNeedsIndexSortCodec codec = new AssertingNeedsIndexSortCodec();
            iwc.SetCodec(codec);
            string parentField = "parent";
            Sort indexSort = new Sort(new SortField("foo", SortField.Type.INT));
            iwc.SetIndexSort(indexSort);
            iwc.SetParentField(parentField);
            LogMergePolicy policy = NewLogMergePolicy();
            // make sure that merge factor is always > 2
            if (policy.GetMergeFactor() <= 2)
            {
                policy.SetMergeFactor(3);
            }

            iwc.SetMergePolicy(policy);
            // add already sorted documents
            codec.numCalls = 0;
            codec.needsIndexSort = false;
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                int numDocs = Random().NextInt(50, 100);
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Documents.Document child1 = new Lucene.Documents.Document();
                    child1.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
                    child1.Add(new NumericDocValuesField("id", i));
                    child1.Add(new NumericDocValuesField("child", 1));
                    child1.Add(new NumericDocValuesField("foo", Random().NextInt()));
                    Lucene.Documents.Document child2 = new Lucene.Documents.Document();
                    child2.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
                    child2.Add(new NumericDocValuesField("id", i));
                    child2.Add(new NumericDocValuesField("child", 2));
                    child2.Add(new NumericDocValuesField("foo", Random().NextInt()));
                    Lucene.Documents.Document parent = new Lucene.Documents.Document();
                    parent.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
                    parent.Add(new NumericDocValuesField("id", i));
                    parent.Add(new NumericDocValuesField("foo", Random().NextInt()));
                    w.AddDocuments(Arrays.AsList(child1, child2, parent));
                    if (Rarely())
                    {
                        w.Commit();
                    }
                }

                w.Commit();
                if (Random().NextBoolean())
                {
                    w.ForceMerge(1, true);
                }
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    LeafReader leaf = ctx.Reader();
                    NumericDocValues parentDISI = leaf.GetNumericDocValues(parentField);
                    NumericDocValues ids = leaf.GetNumericDocValues("id");
                    NumericDocValues children = leaf.GetNumericDocValues("child");
                    int doc;
                    int expectedDocID = 2;
                    while ((doc = parentDISI.NextDoc()) != NO_MORE_DOCS)
                    {
                        AssertEquals(-1, parentDISI.LongValue());
                        AssertEquals(expectedDocID, doc);
                        int id = ids.NextDoc();
                        long child1ID = ids.LongValue();
                        AssertEquals(id, children.NextDoc());
                        long child1 = children.LongValue();
                        AssertEquals(1, child1);
                        id = ids.NextDoc();
                        long child2ID = ids.LongValue();
                        AssertEquals(id, children.NextDoc());
                        long child2 = children.LongValue();
                        AssertEquals(2, child2);
                        int idParent = ids.NextDoc();
                        AssertEquals(id + 1, idParent);
                        long parent = ids.LongValue();
                        AssertEquals(child1ID, parent);
                        AssertEquals(child2ID, parent);
                        expectedDocID += 3;
                    }
                }
            }
        }
    }

    public virtual void TestMixRandomDocumentsWithBlocks()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
            AssertingNeedsIndexSortCodec codec = new AssertingNeedsIndexSortCodec();
            iwc.SetCodec(codec);
            string parentField = "parent";
            Sort indexSort = new Sort(new SortField("foo", SortField.Type.INT));
            iwc.SetIndexSort(indexSort);
            iwc.SetParentField(parentField);
            RandomIndexWriter randomIndexWriter = new RandomIndexWriter(Random(), dir, iwc);
            int numDocs = Random().NextInt(100, 300);
            for (int i = 0; i < numDocs; i++)
            {
                if (Rarely())
                {
                    randomIndexWriter.DeleteDocuments(new Term("id", "" + Random().NextInt(0, i + 1)));
                }

                IList<Lucene.Documents.Document> docs = new List<Lucene.Documents.Document>();
                switch (Random().NextInt(100) % 5)
                {
                    case 4:
                        Lucene.Documents.Document child3 = new Lucene.Documents.Document();
                        child3.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
                        child3.Add(new NumericDocValuesField("type", 2));
                        child3.Add(new NumericDocValuesField("child_ord", 3));
                        child3.Add(new NumericDocValuesField("foo", Random().NextInt()));
                        docs.Add(child3);
                        goto case 3;
                    case 3:
                        Lucene.Documents.Document child2 = new Lucene.Documents.Document();
                        child2.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
                        child2.Add(new NumericDocValuesField("type", 2));
                        child2.Add(new NumericDocValuesField("child_ord", 2));
                        child2.Add(new NumericDocValuesField("foo", Random().NextInt()));
                        docs.Add(child2);
                        goto case 2;
                    case 2:
                        Lucene.Documents.Document child1 = new Lucene.Documents.Document();
                        child1.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
                        child1.Add(new NumericDocValuesField("type", 2));
                        child1.Add(new NumericDocValuesField("child_ord", 1));
                        child1.Add(new NumericDocValuesField("foo", Random().NextInt()));
                        docs.Add(child1);
                        goto case 1;
                    case 1:
                        Lucene.Documents.Document root = new Lucene.Documents.Document();
                        root.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
                        root.Add(new NumericDocValuesField("type", 1));
                        root.Add(new NumericDocValuesField("num_children", docs.Count));
                        root.Add(new NumericDocValuesField("foo", Random().NextInt()));
                        docs.Add(root);
                        randomIndexWriter.AddDocuments(docs);
                        break;
                    case 0:
                        Lucene.Documents.Document single = new Lucene.Documents.Document();
                        single.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
                        single.Add(new NumericDocValuesField("type", 0));
                        single.Add(new NumericDocValuesField("foo", Random().NextInt()));
                        randomIndexWriter.AddDocument(single);
                        break;
                }

                if (Rarely())
                {
                    randomIndexWriter.ForceMerge(1);
                }

                randomIndexWriter.Commit();
            }

            randomIndexWriter.Dispose();
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    LeafReader leaf = ctx.Reader();
                    NumericDocValues parentDISI = leaf.GetNumericDocValues(parentField);
                    AssertNotNull(parentDISI);
                    NumericDocValues type = leaf.GetNumericDocValues("type");
                    NumericDocValues childOrd = leaf.GetNumericDocValues("child_ord");
                    NumericDocValues numChildren = leaf.GetNumericDocValues("num_children");
                    int numCurrentChildren = 0;
                    int totalPendingChildren = 0;
                    string childId = null;
                    for (int i = 0; i < leaf.MaxDoc(); i++)
                    {
                        if (leaf.GetLiveDocs() == null || leaf.GetLiveDocs()[i])
                        {
                            AssertTrue(type.AdvanceExact(i));
                            int typeValue = (int)(type.LongValue());
                            switch (typeValue)
                            {
                                case 2:
                                    AssertFalse(parentDISI.AdvanceExact(i));
                                    AssertTrue(childOrd.AdvanceExact(i));
                                    if (numCurrentChildren == 0)
                                    {
                                        // first child
                                        childId = leaf.StoredFields().Document(i)["id"];
                                        totalPendingChildren = (int)(childOrd.LongValue()) - 1;
                                    }
                                    else
                                    {
                                        AssertNotNull(childId);
                                        AssertEquals(totalPendingChildren--, childOrd.LongValue());
                                        AssertEquals(childId, leaf.StoredFields().Document(i)["id"]);
                                    }

                                    numCurrentChildren++;
                                    break;
                                case 1:
                                    AssertTrue(parentDISI.AdvanceExact(i));
                                    AssertEquals(-1, parentDISI.LongValue());
                                    if (childOrd != null)
                                    {
                                        AssertFalse(childOrd.AdvanceExact(i));
                                    }

                                    AssertTrue(numChildren.AdvanceExact(i));
                                    AssertEquals(0, totalPendingChildren);
                                    AssertEquals(numCurrentChildren, numChildren.LongValue());
                                    if (numCurrentChildren > 0)
                                    {
                                        AssertEquals(childId, leaf.StoredFields().Document(i)["id"]);
                                    }
                                    else
                                    {
                                        AssertNull(childId);
                                    }

                                    numCurrentChildren = 0;
                                    childId = null;
                                    break;
                                case 0:
                                    AssertEquals(-1, parentDISI.LongValue());
                                    AssertTrue(parentDISI.AdvanceExact(i));
                                    if (childOrd != null)
                                    {
                                        AssertFalse(childOrd.AdvanceExact(i));
                                    }

                                    if (numChildren != null)
                                    {
                                        AssertFalse(numChildren.AdvanceExact(i));
                                    }

                                    break;
                                default:
                                    Fail();
                                    break;
                            }
                        }
                    }
                }
            }
        }
    }

    public virtual void TestFlushAfterInconsistentSchema()
    {
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        if (Random().NextBoolean())
        {
            Sort indexSort = new Sort(new SortField("host.name", SortField.Type.STRING));
            iwc.SetIndexSort(indexSort);
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
        {
            Action<Lucene.Documents.Document> addExtraFields = ((doc) =>
            {
                int extraFields = Random().NextInt(100);
                for (int i = 0; i < extraFields; i++)
                {
                    if (Random().NextBoolean())
                    {
                        doc.Add(new NumericDocValuesField("extra-dv-" + i, i));
                    }

                    if (Random().NextBoolean())
                    {
                        doc.Add(new LongField("extra-point-" + i, i, Field.Store.NO));
                    }

                    if (Random().NextBoolean())
                    {
                        doc.Add(new KeywordField("extra-posting-" + i, new BytesRef(Convert.ToString(i)), Field.Store.NO));
                    }
                }
            });
            // first segment
            {
                Lucene.Documents.Document doc = new Lucene.Documents.Document();
                doc.Add(new SortedDocValuesField("host.name", NewBytesRef("h2")));
                doc.Add(new LongField("@timestamp", 1, Field.Store.NO));
                addExtraFields.Accept(doc);
                w.AddDocument(doc);
                w.Commit();
            }

            // second segment
            {
                var doc = new Lucene.Documents.Document();
                doc.Add(new NumericDocValuesField("@timestamp", 2));
                addExtraFields.Accept(doc);
                doc.Add(new SortedDocValuesField("host.name", NewBytesRef("h1")));
                ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(doc)));
                w.Commit();
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w))
            {
                AssertEquals(1, reader.NumDocs());
            }

            // third segment
            {
                var doc = new Lucene.Documents.Document();
                addExtraFields.Accept(doc);
                doc.Add(new LongField("@timestamp", 3, Field.Store.NO));
                doc.Add(new SortedDocValuesField("host.name", NewBytesRef("h1")));
                w.AddDocument(doc);
                w.Commit();
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w))
            {
                AssertEquals(2, reader.NumDocs());
            }
        }
    }
}
