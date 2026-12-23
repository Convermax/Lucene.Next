using static Lucene.Search.DocIdSetIterator;
using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.CheckIndex.Status;
using static Lucene.Index.TermsEnum;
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

namespace Lucene.Tests.Index;
public abstract class BaseDocValuesFormatTestCase : LegacyBaseDocValuesFormatTestCase
{
    public virtual void TestSortedMergeAwayAllValuesWithSkipper()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(SortedDocValuesField.IndexedField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedDocValues dv = GetOnlyLeafReader(ireader).GetSortedDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        AssertEquals(0, skipper.MaxValueCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        AssertFalse(termsEnum.SeekExact(new BytesRef("lucene")));
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef("lucene")));
        AssertEquals(-1, dv.LookupTerm(new BytesRef("lucene")));
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetMergeAwayAllValuesWithSkipper()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(SortedSetDocValuesField.IndexedField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(0, dv.GetValueCount());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        AssertEquals(0, skipper.MaxValueCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        AssertFalse(termsEnum.SeekExact(new BytesRef("lucene")));
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef("lucene")));
        AssertEquals(-1, dv.LookupTerm(new BytesRef("lucene")));
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestNumberMergeAwayAllValuesWithSkipper()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(NumericDocValuesField.IndexedField("field", 5));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        NumericDocValues dv = GetOnlyLeafReader(ireader).GetNumericDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        AssertEquals(0, skipper.MaxValueCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedNumberMergeAwayAllValuesWithSkipper()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(SortedNumericDocValuesField.IndexedField("field", 5));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedNumericDocValues dv = GetOnlyLeafReader(ireader).GetSortedNumericDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        AssertEquals(0, skipper.MaxValueCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        ireader.Dispose();
        directory.Dispose();
    }

    // same as testSortedMergeAwayAllValues but on more than 1024 docs to have sparse encoding on
    public virtual void TestSortedMergeAwayAllValuesLargeSegmentWithSkipper()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(SortedDocValuesField.IndexedField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedDocValues dv = GetOnlyLeafReader(ireader).GetSortedDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        AssertEquals(0, skipper.MaxValueCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        AssertFalse(termsEnum.SeekExact(new BytesRef("lucene")));
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef("lucene")));
        AssertEquals(-1, dv.LookupTerm(new BytesRef("lucene")));
        ireader.Dispose();
        directory.Dispose();
    }

    // same as testSortedSetMergeAwayAllValues but on more than 1024 docs to have sparse encoding on
    public virtual void TestSortedSetMergeAwayAllValuesLargeSegmentWithSkipper()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(SortedSetDocValuesField.IndexedField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        AssertEquals(0, skipper.MaxValueCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        AssertFalse(termsEnum.SeekExact(new BytesRef("lucene")));
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef("lucene")));
        AssertEquals(-1, dv.LookupTerm(new BytesRef("lucene")));
        ireader.Dispose();
        directory.Dispose();
    }

    // same as testNumericMergeAwayAllValues but on more than 1024 docs to have sparse encoding on
    public virtual void TestNumericMergeAwayAllValuesLargeSegmentWithSkipper()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(NumericDocValuesField.IndexedField("field", 42L));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        NumericDocValues dv = GetOnlyLeafReader(ireader).GetNumericDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        AssertEquals(0, skipper.MaxValueCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        ireader.Dispose();
        directory.Dispose();
    }

    // same as testSortedNumericMergeAwayAllValues but on more than 1024 docs to have sparse encoding
    // on
    public virtual void TestSortedNumericMergeAwayAllValuesLargeSegmentWithSkipper()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(SortedNumericDocValuesField.IndexedField("field", 42L));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedNumericDocValues dv = GetOnlyLeafReader(ireader).GetSortedNumericDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        AssertEquals(0, skipper.MaxValueCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestMaxValueCountWithSkipper()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NumericDocValuesField.IndexedField("numeric", 1));
        doc.Add(SortedDocValuesField.IndexedField("sorted", NewBytesRef("a")));
        doc.Add(SortedNumericDocValuesField.IndexedField("sorted_numeric", 1));
        doc.Add(SortedSetDocValuesField.IndexedField("sorted_set", NewBytesRef("a")));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NumericDocValuesField.IndexedField("numeric", 2));
        doc.Add(SortedDocValuesField.IndexedField("sorted", NewBytesRef("b")));
        doc.Add(SortedNumericDocValuesField.IndexedField("sorted_numeric", 1));
        doc.Add(SortedNumericDocValuesField.IndexedField("sorted_numeric", 2));
        doc.Add(SortedNumericDocValuesField.IndexedField("sorted_numeric", 3));
        doc.Add(SortedSetDocValuesField.IndexedField("sorted_set", NewBytesRef("a")));
        doc.Add(SortedSetDocValuesField.IndexedField("sorted_set", NewBytesRef("b")));
        writer.AddDocument(doc);
        writer.ForceMerge(1);
        Lucene.Index.DirectoryReader reader = writer.GetReader();
        writer.Dispose();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        AssertEquals(1, leafReader.GetDocValuesSkipper("numeric").MaxValueCount());
        AssertEquals(1, leafReader.GetDocValuesSkipper("sorted").MaxValueCount());
        AssertEquals(3, leafReader.GetDocValuesSkipper("sorted_numeric").MaxValueCount());
        AssertEquals(2, leafReader.GetDocValuesSkipper("sorted_set").MaxValueCount());
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestNumericDocValuesWithSkipperSmall()
    {
        DoTestNumericDocValuesWithSkipper(Random().NextInt(1, 1000));
    }

    public virtual void TestNumericDocValuesWithSkipperMedium()
    {
        DoTestNumericDocValuesWithSkipper(Random().NextInt(1000, 1500));
    }

    [Nightly]
    public virtual void TestNumericDocValuesWithSkipperBig()
    {
        DoTestNumericDocValuesWithSkipper(Random().NextInt(50000, 100000));
    }

    private void DoTestNumericDocValuesWithSkipper(int totalDocs)
    {
        RandomLongValues values = RandomLongValues.Random(Random());
        AssertDocValuesWithSkipper(totalDocs, new AnonymousTestDocValueSkipper(values));
    }

    private sealed class AnonymousDocValuesWrapper : DocValuesWrapper
    {
        public int Advance(int target)
        {
            return numericDocValues.Advance(target);
        }

        public bool AdvanceExact(int target)
        {
            return numericDocValues.AdvanceExact(target);
        }

        public long MaxValue()
        {
            return numericDocValues.LongValue();
        }

        public long MinValue()
        {
            return numericDocValues.LongValue();
        }

        public int DocID()
        {
            return numericDocValues.DocID();
        }

        public int DocValueCount()
        {
            return 1;
        }

        private readonly NumericDocValues numericDocValues;
        public AnonymousDocValuesWrapper(NumericDocValues numericDocValues)
        {
            this.numericDocValues = numericDocValues;
        }
    }

    private sealed class AnonymousTestDocValueSkipper : TestDocValueSkipper
    {
        public void PopulateDoc(Lucene.Document.Document doc)
        {
            doc.Add(NumericDocValuesField.IndexedField("test", values.NextValue()));
        }

        public DocValuesWrapper DocValuesWrapper(LeafReader leafReader)
        {
            NumericDocValues numericDocValues = leafReader.GetNumericDocValues("test");
            return new AnonymousDocValuesWrapper(numericDocValues);
        }

        public DocValuesSkipper DocValuesSkipper(LeafReader leafReader)
        {
            return leafReader.GetDocValuesSkipper("test");
        }

        private readonly RandomLongValues values;
        public AnonymousTestDocValueSkipper(RandomLongValues values)
        {
            this.values = values;
        }
    }

    public virtual void TestSortedNumericDocValuesWithSkipperSmall()
    {
        DoTestSortedNumericDocValuesWithSkipper(Random().NextInt(1, 1000));
    }

    public virtual void TestSortedNumericDocValuesWithSkipperMedium()
    {
        DoTestSortedNumericDocValuesWithSkipper(Random().NextInt(1000, 1500));
    }

    [Nightly]
    public virtual void TestSortedNumericDocValuesWithSkipperBig()
    {
        DoTestSortedNumericDocValuesWithSkipper(Random().NextInt(50000, 100000));
    }

    private void DoTestSortedNumericDocValuesWithSkipper(int totalDocs)
    {
        RandomLongValues values = RandomLongValues.Random(Random());
        AssertDocValuesWithSkipper(totalDocs, new AnonymousTestDocValueSkipper1(values));
    }

    private sealed class AnonymousDocValuesWrapper1 : DocValuesWrapper
    {
        internal long max;
        internal long min;
        public int Advance(int target)
        {
            int doc = sortedNumericDocValues.Advance(target);
            if (doc != NO_MORE_DOCS)
            {
                ReadValues();
            }

            return doc;
        }

        public bool AdvanceExact(int target)
        {
            if (sortedNumericDocValues.AdvanceExact(target))
            {
                ReadValues();
                return true;
            }

            return false;
        }

        private void ReadValues()
        {
            max = long.MinValue;
            min = long.MaxValue;
            for (int i = 0; i < sortedNumericDocValues.DocValueCount(); i++)
            {
                long value = sortedNumericDocValues.NextValue();
                max = Math.Max(max, value);
                min = Math.Min(min, value);
            }
        }

        public long MaxValue()
        {
            return max;
        }

        public long MinValue()
        {
            return min;
        }

        public int DocID()
        {
            return sortedNumericDocValues.DocID();
        }

        public int DocValueCount()
        {
            return sortedNumericDocValues.DocValueCount();
        }

        private readonly SortedNumericDocValues sortedNumericDocValues;
        public AnonymousDocValuesWrapper1(SortedNumericDocValues sortedNumericDocValues)
        {
            this.sortedNumericDocValues = sortedNumericDocValues;
        }
    }

    private sealed class AnonymousTestDocValueSkipper1 : TestDocValueSkipper
    {
        public void PopulateDoc(Lucene.Document.Document doc)
        {
            for (int j = 0; j < Random().NextInt(1, 3); j++)
            {
                doc.Add(SortedNumericDocValuesField.IndexedField("test", values.NextValue()));
            }
        }

        public DocValuesWrapper DocValuesWrapper(LeafReader leafReader)
        {
            SortedNumericDocValues sortedNumericDocValues = leafReader.GetSortedNumericDocValues("test");
            return new AnonymousDocValuesWrapper1(sortedNumericDocValues);
        }

        public DocValuesSkipper DocValuesSkipper(LeafReader leafReader)
        {
            return leafReader.GetDocValuesSkipper("test");
        }

        private readonly RandomLongValues values;
        public AnonymousTestDocValueSkipper1(RandomLongValues values)
        {
            this.values = values;
        }
    }

    public virtual void TestSortedDocValuesWithSkipperSmall()
    {
        DoTestSortedDocValuesWithSkipper(Random().NextInt(1, 1000));
    }

    public virtual void TestSortedDocValuesWithSkipperMedium()
    {
        DoTestSortedDocValuesWithSkipper(Random().NextInt(1000, 1500));
    }

    [Nightly]
    public virtual void TestSortedDocValuesWithSkipperBig()
    {
        DoTestSortedDocValuesWithSkipper(Random().NextInt(50000, 100000));
    }

    private void DoTestSortedDocValuesWithSkipper(int totalDocs)
    {
        AssertDocValuesWithSkipper(totalDocs, new AnonymousTestDocValueSkipper2());
    }

    private sealed class AnonymousDocValuesWrapper2 : DocValuesWrapper
    {
        public int Advance(int target)
        {
            return sortedDocValues.Advance(target);
        }

        public bool AdvanceExact(int target)
        {
            return sortedDocValues.AdvanceExact(target);
        }

        public long MaxValue()
        {
            return sortedDocValues.OrdValue();
        }

        public long MinValue()
        {
            return sortedDocValues.OrdValue();
        }

        public int DocID()
        {
            return sortedDocValues.DocID();
        }

        public int DocValueCount()
        {
            return 1;
        }

        private readonly SortedDocValues sortedDocValues;
        public AnonymousDocValuesWrapper2(SortedDocValues sortedDocValues)
        {
            this.sortedDocValues = sortedDocValues;
        }
    }

    private sealed class AnonymousTestDocValueSkipper2 : TestDocValueSkipper
    {
        public void PopulateDoc(Lucene.Document.Document doc)
        {
            doc.Add(SortedDocValuesField.IndexedField("test", TestUtil.RandomBinaryTerm(Random())));
        }

        public DocValuesWrapper DocValuesWrapper(LeafReader leafReader)
        {
            SortedDocValues sortedDocValues = leafReader.GetSortedDocValues("test");
            return new AnonymousDocValuesWrapper2(sortedDocValues);
        }

        public DocValuesSkipper DocValuesSkipper(LeafReader leafReader)
        {
            return leafReader.GetDocValuesSkipper("test");
        }
    }

    public virtual void TestSortedSetDocValuesWithSkipperSmall()
    {
        DoTestSortedSetDocValuesWithSkipper(Random().NextInt(1, 1000));
    }

    public virtual void TestSortedSetDocValuesWithSkipperMedium()
    {
        DoTestSortedSetDocValuesWithSkipper(Random().NextInt(1000, 1500));
    }

    [Nightly]
    public virtual void TestSortedSetDocValuesWithSkipperBig()
    {
        DoTestSortedSetDocValuesWithSkipper(Random().NextInt(50000, 100000));
    }

    private void DoTestSortedSetDocValuesWithSkipper(int totalDocs)
    {
        AssertDocValuesWithSkipper(totalDocs, new AnonymousTestDocValueSkipper3());
    }

    private sealed class AnonymousDocValuesWrapper3 : DocValuesWrapper
    {
        internal long max;
        internal long min;
        public int Advance(int target)
        {
            int doc = sortedSetDocValues.Advance(target);
            if (doc != NO_MORE_DOCS)
            {
                ReadValues();
            }

            return doc;
        }

        public bool AdvanceExact(int target)
        {
            if (sortedSetDocValues.AdvanceExact(target))
            {
                ReadValues();
                return true;
            }

            return false;
        }

        private void ReadValues()
        {
            max = long.MinValue;
            min = long.MaxValue;
            for (int i = 0; i < sortedSetDocValues.DocValueCount(); i++)
            {
                long value = sortedSetDocValues.NextOrd();
                max = Math.Max(max, value);
                min = Math.Min(min, value);
            }
        }

        public long MaxValue()
        {
            return max;
        }

        public long MinValue()
        {
            return min;
        }

        public int DocID()
        {
            return sortedSetDocValues.DocID();
        }

        public int DocValueCount()
        {
            return sortedSetDocValues.DocValueCount();
        }

        private readonly SortedSetDocValues sortedSetDocValues;
        public AnonymousDocValuesWrapper3(SortedSetDocValues sortedSetDocValues)
        {
            this.sortedSetDocValues = sortedSetDocValues;
        }
    }

    private sealed class AnonymousTestDocValueSkipper3 : TestDocValueSkipper
    {
        public void PopulateDoc(Lucene.Document.Document doc)
        {
            for (int j = 0; j < Random().NextInt(1, 3); j++)
            {
                doc.Add(SortedSetDocValuesField.IndexedField("test", TestUtil.RandomBinaryTerm(Random())));
            }
        }

        public DocValuesWrapper DocValuesWrapper(LeafReader leafReader)
        {
            SortedSetDocValues sortedSetDocValues = leafReader.GetSortedSetDocValues("test");
            return new AnonymousDocValuesWrapper3(sortedSetDocValues);
        }

        public DocValuesSkipper DocValuesSkipper(LeafReader leafReader)
        {
            return leafReader.GetDocValuesSkipper("test");
        }
    }

    private void AssertDocValuesWithSkipper(int totalDocs, TestDocValueSkipper testDocValueSkipper)
    {
        Func<bool> booleanSupplier;
        switch (Random().NextInt(3))
        {
            case 0:
                booleanSupplier = (() => true);
                break;
            case 1:
                booleanSupplier = (() => Random().NextBoolean());
                break;
            case 2:
                booleanSupplier = (() => Random().NextBoolean() && Random().NextBoolean());
                break;
            default:
                throw new InvalidOperationException();
                break;
        }

        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        int numDocs = 0;
        for (int i = 0; i < totalDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (booleanSupplier.Get())
            {
                testDocValueSkipper.PopulateDoc(doc);
                numDocs++;
            }

            writer.AddDocument(doc);
            if (Rarely())
            {
                writer.Commit();
            }
        }

        writer.Flush();
        if (Random().NextBoolean())
        {
            writer.ForceMerge(1);
        }

        IndexReader r = writer.GetReader();
        int readDocs = 0;
        foreach (LeafReaderContext readerContext in r.Leaves())
        {
            LeafReader reader = readerContext.Reader();
            System.IO.MemoryStream bos = new System.IO.MemoryStream(1024);
            System.IO.StreamWriter infoStream = new System.IO.StreamWriter(bos, Encoding.UTF8);
            infoStream.AutoFlush = false;
            Lucene.Index.CheckIndex.Status.DocValuesStatus status = CheckIndex.TestDocValues((CodecReader)(reader), infoStream, true);
            if (status.error != null)
            {
                throw new Exception(nameof(Exception), status.error);
            }

            readDocs += AssertDocValuesSkipSequential(testDocValueSkipper.DocValuesWrapper(reader), testDocValueSkipper.DocValuesSkipper(reader));
            for (int i = 0; i < 10; i++)
            {
                AssertDocValuesSkipRandom(testDocValueSkipper.DocValuesWrapper(reader), testDocValueSkipper.DocValuesSkipper(reader), reader.MaxDoc());
            }
        }

        AssertEquals(numDocs, readDocs);
        IOUtils.Dispose(r, writer, directory);
    }

    private int AssertDocValuesSkipSequential(DocValuesWrapper iterator, DocValuesSkipper skipper)
    {
        if (skipper == null)
        {
            return 0;
        }

        AssertEquals(-1, iterator.DocID());
        AssertEquals(-1, skipper.MinDocID(0));
        AssertEquals(-1, skipper.MaxDocID(0));
        iterator.Advance(0);
        int docCount = 0;
        int maxValueCount = 0;
        while (true)
        {
            int previousMaxDoc = skipper.MaxDocID(0);
            skipper.Advance(previousMaxDoc + 1);
            AssertTrue(skipper.MinDocID(0) > previousMaxDoc);
            AssertEquals(iterator.DocID(), skipper.MinDocID(0));
            if (skipper.MinDocID(0) == NO_MORE_DOCS)
            {
                AssertEquals(NO_MORE_DOCS, skipper.MaxDocID(0));
                break;
            }

            AssertTrue(skipper.DocCount(0) > 0);
            int maxDoc = -1;
            long minVal = long.MaxValue;
            long maxVal = long.MinValue;
            for (int i = 0; i < skipper.DocCount(0); ++i)
            {
                AssertNotEquals(NO_MORE_DOCS, iterator.DocID());
                maxDoc = Math.Max(maxDoc, iterator.DocID());
                minVal = Math.Min(minVal, iterator.MinValue());
                maxVal = Math.Max(maxVal, iterator.MaxValue());
                maxValueCount = Math.Max(maxValueCount, iterator.DocValueCount());
                iterator.Advance(iterator.DocID() + 1);
            }

            AssertEquals(maxDoc, skipper.MaxDocID(0));
            AssertEquals(minVal, skipper.MinValue(0));
            AssertEquals(maxVal, skipper.MaxValue(0));
            docCount += skipper.DocCount(0);
            for (int level = 1; level < skipper.NumLevels(); level++)
            {
                AssertTrue(skipper.MinDocID(0) >= skipper.MinDocID(level));
                AssertTrue(skipper.MaxDocID(0) <= skipper.MaxDocID(level));
                AssertTrue(skipper.MinValue(0) >= skipper.MinValue(level));
                AssertTrue(skipper.MaxValue(0) <= skipper.MaxValue(level));
                AssertTrue(skipper.DocCount(0) < skipper.DocCount(level));
            }
        }

        AssertEquals(docCount, skipper.DocCount());
        AssertEquals(maxValueCount, skipper.MaxValueCount());
        return docCount;
    }

    private static void AssertDocValuesSkipRandom(DocValuesWrapper iterator, DocValuesSkipper skipper, int maxDoc)
    {
        if (skipper == null)
        {
            return;
        }

        int nextLevel = 0;
        while (true)
        {
            int doc = Random().NextInt(skipper.MaxDocID(nextLevel), maxDoc + 1) + 1;
            skipper.Advance(doc);
            if (skipper.MinDocID(0) == NO_MORE_DOCS)
            {
                AssertEquals(NO_MORE_DOCS, skipper.MaxDocID(0));
                return;
            }

            if (iterator.AdvanceExact(doc))
            {
                for (int level = 0; level < skipper.NumLevels(); level++)
                {
                    AssertTrue(iterator.DocID() >= skipper.MinDocID(level));
                    AssertTrue(iterator.DocID() <= skipper.MaxDocID(level));
                    AssertTrue(iterator.MinValue() >= skipper.MinValue(level));
                    AssertTrue(iterator.MaxValue() <= skipper.MaxValue(level));
                }
            }

            nextLevel = Random().NextInt(skipper.NumLevels());
        }
    }

    private interface TestDocValueSkipper
    {
        void PopulateDoc(Lucene.Document.Document doc);
        DocValuesWrapper DocValuesWrapper(LeafReader leafReader);
        DocValuesSkipper DocValuesSkipper(LeafReader leafReader);
    }

    private interface DocValuesWrapper
    {
        int Advance(int target);
        bool AdvanceExact(int target);
        long MaxValue();
        long MinValue();
        int DocID();
        int DocValueCount();
    }

    public virtual void TestRandomNumericBulkFuzz()
    {
        DoTestRandomBulkFuzz(DocValuesBulkFuzz.Kind.NUMERIC);
    }

    public virtual void TestRandomSortedNumericBulkFuzz()
    {
        DoTestRandomBulkFuzz(DocValuesBulkFuzz.Kind.SORTED_NUMERIC);
    }

    public virtual void TestRandomBinaryBulkFuzz()
    {
        DoTestRandomBulkFuzz(DocValuesBulkFuzz.Kind.BINARY);
    }

    public virtual void TestRandomSortedBulkFuzz()
    {
        DoTestRandomBulkFuzz(DocValuesBulkFuzz.Kind.SORTED);
    }

    public virtual void TestRandomSortedSetBulkFuzz()
    {
        DoTestRandomBulkFuzz(DocValuesBulkFuzz.Kind.SORTED_SET);
    }

    private void DoTestRandomBulkFuzz(DocValuesBulkFuzz.Kind kind)
    {
        DocValuesBulkFuzz.RunAll(kind, this.MaybeWrapWithMergingReader);
    }

    public virtual void TestMismatchedFields()
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        Lucene.Index.IndexWriter w1 = new Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("binary", new BytesRef("lucene")));
        doc.Add(new NumericDocValuesField("numeric", 0L));
        doc.Add(new SortedDocValuesField("sorted", new BytesRef("search")));
        doc.Add(new SortedNumericDocValuesField("sorted_numeric", 1L));
        doc.Add(new SortedSetDocValuesField("sorted_set", new BytesRef("engine")));
        w1.AddDocument(doc);
        Lucene.Store.Directory dir2 = NewDirectory();
        Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig().SetMergeScheduler(new SerialMergeScheduler()));
        w2.AddDocument(doc);
        w2.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w1);
        w1.Dispose();
        w2.AddIndexes(new MismatchedCodecReader((CodecReader)(GetOnlyLeafReader(reader)), Random()));
        reader.Dispose();
        w2.ForceMerge(1);
        reader = DirectoryReader.Open(w2);
        w2.Dispose();
        LeafReader leafReader = GetOnlyLeafReader(reader);
        BinaryDocValues bdv = leafReader.GetBinaryDocValues("binary");
        AssertNotNull(bdv);
        AssertEquals(0, bdv.NextDoc());
        AssertEquals(new BytesRef("lucene"), bdv.BinaryValue());
        AssertEquals(1, bdv.NextDoc());
        AssertEquals(new BytesRef("lucene"), bdv.BinaryValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, bdv.NextDoc());
        NumericDocValues ndv = leafReader.GetNumericDocValues("numeric");
        AssertNotNull(ndv);
        AssertEquals(0, ndv.NextDoc());
        AssertEquals(0, ndv.LongValue());
        AssertEquals(1, ndv.NextDoc());
        AssertEquals(0, ndv.LongValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, ndv.NextDoc());
        SortedDocValues sdv = leafReader.GetSortedDocValues("sorted");
        AssertNotNull(sdv);
        AssertEquals(0, sdv.NextDoc());
        AssertEquals(new BytesRef("search"), sdv.LookupOrd(sdv.OrdValue()));
        AssertEquals(1, sdv.NextDoc());
        AssertEquals(new BytesRef("search"), sdv.LookupOrd(sdv.OrdValue()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, sdv.NextDoc());
        SortedNumericDocValues sndv = leafReader.GetSortedNumericDocValues("sorted_numeric");
        AssertNotNull(sndv);
        AssertEquals(0, sndv.NextDoc());
        AssertEquals(1, sndv.NextValue());
        AssertEquals(1, sndv.NextDoc());
        AssertEquals(1, sndv.NextValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, sndv.NextDoc());
        SortedSetDocValues ssdv = leafReader.GetSortedSetDocValues("sorted_set");
        AssertNotNull(ssdv);
        AssertEquals(0, ssdv.NextDoc());
        AssertEquals(new BytesRef("engine"), ssdv.LookupOrd(ssdv.NextOrd()));
        AssertEquals(1, ssdv.NextDoc());
        AssertEquals(new BytesRef("engine"), ssdv.LookupOrd(ssdv.NextOrd()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, ssdv.NextDoc());
        IOUtils.Dispose(reader, w2, dir1, dir2);
    }

    public virtual void TestRandomDenseNumericIntoBitSet()
    {
        DoTestRandomIntoBitSet(((doc) => doc.Add(new NumericDocValuesField("num", Random().NextLong()))), ((reader) => reader.GetNumericDocValues("num")), (() => true));
    }

    public virtual void TestRandomSparseNumericIntoBitSet()
    {
        DoTestRandomIntoBitSet(((doc) => doc.Add(new NumericDocValuesField("num", Random().NextLong()))), ((reader) => reader.GetNumericDocValues("num")), (() => Random().NextBoolean() ? Random().NextBoolean() : Random().NextInt(50) == 0));
    }

    public virtual void TestRandomDenseSortedNumericIntoBitSet()
    {
        DoTestRandomIntoBitSet(((doc) =>
        {
            doc.Add(new SortedNumericDocValuesField("num", Random().NextLong()));
            doc.Add(new SortedNumericDocValuesField("num", Random().NextLong()));
        }), ((reader) => reader.GetSortedNumericDocValues("num")), (() => true));
    }

    public virtual void TestRandomSparseSortedNumericIntoBitSet()
    {
        int n = Random().NextInt(50) + 1;
        DoTestRandomIntoBitSet(((doc) =>
        {
            doc.Add(new SortedNumericDocValuesField("num", Random().NextLong()));
            doc.Add(new SortedNumericDocValuesField("num", Random().NextLong()));
        }), ((reader) => reader.GetSortedNumericDocValues("num")), (() => Random().NextInt(n) == 0));
    }

    public virtual void TestRandomDenseSortedIntoBitSet()
    {
        DoTestRandomIntoBitSet(((doc) => doc.Add(new SortedDocValuesField("num", new BytesRef("" + Random().NextLong())))), ((reader) => reader.GetSortedDocValues("num")), (() => true));
    }

    public virtual void TestRandomSparseSortedIntoBitSet()
    {
        int n = Random().NextInt(50) + 1;
        DoTestRandomIntoBitSet(((doc) => doc.Add(new SortedDocValuesField("num", new BytesRef("" + Random().NextLong())))), ((reader) => reader.GetSortedDocValues("num")), (() => Random().NextInt(n) == 0));
    }

    public virtual void TestRandomDenseSortedSetIntoBitSet()
    {
        DoTestRandomIntoBitSet(((doc) =>
        {
            doc.Add(new SortedSetDocValuesField("num", new BytesRef("" + Random().NextLong())));
            doc.Add(new SortedSetDocValuesField("num", new BytesRef("" + Random().NextLong())));
        }), ((reader) => reader.GetSortedSetDocValues("num")), (() => true));
    }

    public virtual void TestRandomSparseSortedSetIntoBitSet()
    {
        int n = Random().NextInt(50) + 1;
        DoTestRandomIntoBitSet(((doc) =>
        {
            doc.Add(new SortedSetDocValuesField("num", new BytesRef("" + Random().NextLong())));
            doc.Add(new SortedSetDocValuesField("num", new BytesRef("" + Random().NextLong())));
        }), ((reader) => reader.GetSortedSetDocValues("num")), (() => Random().NextInt(n) == 0));
    }

    public virtual void TestRandomDenseBinaryIntoBitSet()
    {
        DoTestRandomIntoBitSet(((doc) =>
        {
            byte[] bytes = new byte[10];
            Random().NextBytes(bytes);
            doc.Add(new BinaryDocValuesField("num", new BytesRef(bytes)));
        }), ((reader) => reader.GetBinaryDocValues("num")), (() => true));
    }

    public virtual void TestRandomSparseBinaryIntoBitSet()
    {
        int n = Random().NextInt(50) + 1;
        DoTestRandomIntoBitSet(((doc) =>
        {
            byte[] bytes = new byte[10];
            Random().NextBytes(bytes);
            doc.Add(new BinaryDocValuesField("num", new BytesRef(bytes)));
        }), ((reader) => reader.GetBinaryDocValues("num")), (() => Random().NextInt(n) == 0));
    }

    public virtual void DoTestRandomIntoBitSet(Action<Lucene.Document.Document> consumer, IOFunction<LeafReader, DocIdSetIterator> producer, Func<bool> addDocument)
    {
        int numDocs = AtLeast(100);
        int docsWithField = 0;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (addDocument.Get())
                    {
                        docsWithField++;
                        consumer.Accept(doc);
                    }

                    w.AddDocument(doc);
                }

                w.Commit();
                w.ForceMerge(1);
                using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w))
                {
                    LeafReader leaf = GetOnlyLeafReader(reader);
                    for (int i = 0; i < 20; i++)
                    {
                        int start = Random().NextInt(numDocs - 1);
                        int upTo = Random().NextInt(start, numDocs);
                        int offset = start == 0 ? 0 : Random().NextInt(start);
                        FixedBitSet bitSet = new FixedBitSet(numDocs - offset);
                        FixedBitSet expectedBitSet = new FixedBitSet(numDocs - offset);
                        DocIdSetIterator values = producer(leaf);
                        DocIdSetIterator expected = producer(leaf);
                        if (docsWithField == 0)
                        {
                            AssertNull(values);
                            // no more to be tested
                            return;
                        }

                        AssertNotNull(values);
                        values.Advance(start);
                        expected.Advance(start);
                        AssertEquals(expected.DocID(), values.DocID());
                        if (values.DocID() == NO_MORE_DOCS)
                        {
                            continue;
                        }

                        values.IntoBitSet(upTo, bitSet, offset);
                        for (int doc = expected.DocID(); doc < upTo; doc = expected.NextDoc())
                        {
                            expectedBitSet.Set(doc - offset);
                        }

                        AssertEquals(expected.DocID(), values.DocID());
                        AssertEquals(expectedBitSet, bitSet);
                    }
                }
            }
        }
    }

    public virtual void TestDocIDRunEndNumericRange()
    {
        DoTestDocIDRunEnd(false, (doc, v) => doc.Add(NumericDocValuesField.IndexedField("f", v)), (leaf, domain) =>
        {
            NumericDocValues values = leaf.GetNumericDocValues("f");
            if (values == null)
            {
                return;
            }

            long a = TestUtil.NextLong(Random(), 0, domain);
            long b = TestUtil.NextLong(Random(), 0, domain);
            long min = Math.Min(a, b);
            long max = Math.Max(a, b);
            TwoPhaseIterator tpi = DocValuesRangeIterator.ForRange(values, leaf.GetDocValuesSkipper("f"), min, max);
            NumericDocValues truth = leaf.GetNumericDocValues("f");
            FixedBitSet expected = ExpectedMatches(truth, IOBooleanSupplier.ToSupplier(() => truth.LongValue() >= min && truth.LongValue() <= max), leaf.MaxDoc());
            AssertDocIDRunEnds(tpi, expected, leaf.MaxDoc());
        });
    }

    public virtual void TestDocIDRunEndSortedNumericRange()
    {
        DoTestDocIDRunEnd(true, (doc, v) => doc.Add(SortedNumericDocValuesField.IndexedField("f", v)), (leaf, domain) =>
        {
            SortedNumericDocValues values = leaf.GetSortedNumericDocValues("f");
            if (values == null)
            {
                return;
            }

            long a = TestUtil.NextLong(Random(), 0, domain);
            long b = TestUtil.NextLong(Random(), 0, domain);
            long min = Math.Min(a, b);
            long max = Math.Max(a, b);
            TwoPhaseIterator tpi = DocValuesRangeIterator.ForRange(values, leaf.GetDocValuesSkipper("f"), min, max);
            SortedNumericDocValues truth = leaf.GetSortedNumericDocValues("f");
            FixedBitSet expected = ExpectedMatches(truth, IOBooleanSupplier.ToSupplier(() =>
            {
                for (int j = 0; j < truth.DocValueCount(); j++)
                {
                    long v = truth.NextValue();
                    if (v >= min && v <= max)
                    {
                        return true;
                    }
                }

                return false;
            }), leaf.MaxDoc());
            AssertDocIDRunEnds(tpi, expected, leaf.MaxDoc());
        });
    }

    public virtual void TestDocIDRunEndSortedOrdinalRange()
    {
        DoTestDocIDRunEnd(false, (doc, v) => doc.Add(SortedDocValuesField.IndexedField("f", FixedWidthTerm(v))), (leaf, _) =>
        {
            SortedDocValues values = leaf.GetSortedDocValues("f");
            if (values == null || values.GetValueCount() == 0)
            {
                return;
            }

            int a = Random().NextInt(values.GetValueCount());
            int b = Random().NextInt(values.GetValueCount());
            int minOrd = Math.Min(a, b);
            int maxOrd = Math.Max(a, b);
            TwoPhaseIterator tpi = DocValuesRangeIterator.ForOrdinalRange(values, leaf.GetDocValuesSkipper("f"), minOrd, maxOrd);
            SortedDocValues truth = leaf.GetSortedDocValues("f");
            FixedBitSet expected = ExpectedMatches(truth, IOBooleanSupplier.ToSupplier(() => truth.OrdValue() >= minOrd && truth.OrdValue() <= maxOrd), leaf.MaxDoc());
            AssertDocIDRunEnds(tpi, expected, leaf.MaxDoc());
        });
    }

    public virtual void TestDocIDRunEndSortedSetOrdinalRange()
    {
        DoTestDocIDRunEnd(true, (doc, v) => doc.Add(SortedSetDocValuesField.IndexedField("f", FixedWidthTerm(v))), (leaf, _) => CheckSortedSetRunEnds(leaf, false));
    }

    public virtual void TestDocIDRunEndSortedSetOrdinalSet()
    {
        DoTestDocIDRunEnd(true, (doc, v) => doc.Add(SortedSetDocValuesField.IndexedField("f", FixedWidthTerm(v))), (leaf, _) => CheckSortedSetRunEnds(leaf, true));
    }

    private void CheckSortedSetRunEnds(LeafReader leaf, bool ordinalSet)
    {
        SortedSetDocValues values = leaf.GetSortedSetDocValues("f");
        if (values == null || values.GetValueCount() == 0)
        {
            return;
        }

        long valueCount = values.GetValueCount();
        LongBitSet ords = new LongBitSet(valueCount);
        long minOrd = -1;
        long maxOrd = -1;
        if (ordinalSet)
        {
            // every other ordinal: non-contiguous, the GH#16450 shape
            for (long o = Random().NextInt(2); o < valueCount; o += 2)
            {
                ords.Set(o);
                if (minOrd == -1)
                {
                    minOrd = o;
                }

                maxOrd = o;
            }

            if (minOrd == -1)
            {
                return;
            }
        }
        else
        {
            long a = TestUtil.NextLong(Random(), 0, valueCount - 1);
            long b = TestUtil.NextLong(Random(), 0, valueCount - 1);
            minOrd = Math.Min(a, b);
            maxOrd = Math.Max(a, b);
            ords.Set(minOrd, maxOrd + 1);
        }

        TwoPhaseIterator tpi = ordinalSet ? DocValuesRangeIterator.ForOrdinalSet(values, leaf.GetDocValuesSkipper("f"), minOrd, maxOrd, ords) : DocValuesRangeIterator.ForOrdinalRange(values, leaf.GetDocValuesSkipper("f"), minOrd, maxOrd);
        SortedSetDocValues truth = leaf.GetSortedSetDocValues("f");
        FixedBitSet expected = ExpectedMatches(truth, IOBooleanSupplier.ToSupplier(() =>
        {
            for (int j = 0; j < truth.DocValueCount(); j++)
            {
                if (ords.Get(truth.NextOrd()))
                {
                    return true;
                }
            }

            return false;
        }), leaf.MaxDoc());
        AssertDocIDRunEnds(tpi, expected, leaf.MaxDoc());
    }

    /// <summary>
    /// Brute-force oracle: walks {@code truth} and records every doc where {@code matches} holds.
    /// </summary>
    private static FixedBitSet ExpectedMatches(DocIdSetIterator truth, IOBooleanSupplier matches, int maxDoc)
    {
        FixedBitSet expected = new FixedBitSet(maxDoc);
        for (int d = truth.NextDoc(); d != NO_MORE_DOCS; d = truth.NextDoc())
        {
            if (matches.Get())
            {
                expected.Set(d);
            }
        }

        return expected;
    }

    private delegate void RunEndDocPopulator(Lucene.Document.Document doc, long value);

    private delegate void RunEndChecker(LeafReader leaf, long domain);

    /// <summary>
    /// Indexes a random skip-indexed field whose values are drawn from a small domain (random or
    /// clustered in doc-ID order, with random gaps) and runs {@code checker} against every leaf.
    /// </summary>
    private void DoTestDocIDRunEnd(bool multiValued, RunEndDocPopulator populate, RunEndChecker checker)
    {
        int totalDocs = TestUtil.NextInt(Random(), 1, 1500);
        long domain = TestUtil.NextInt(Random(), 5, 100);
        bool clustered = Random().NextBoolean();
        int missingOneIn = TestUtil.NextInt(Random(), 0, 4);
        using (Lucene.Store.Directory dir = NewDirectory())
        using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir))
        {
            for (int i = 0; i < totalDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                if (missingOneIn == 0 || Random().NextInt(missingOneIn + 1) != 0)
                {
                    int count = multiValued ? TestUtil.NextInt(Random(), 1, 2) : 1;
                    for (int j = 0; j < count; j++)
                    {
                        long v = clustered && j == 0 ? i * domain / totalDocs : TestUtil.NextLong(Random(), 0, domain);
                        populate(doc, v);
                    }
                }

                w.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                w.ForceMerge(1);
            }

            using (IndexReader r = w.GetReader())
            {
                foreach (LeafReaderContext ctx in r.Leaves())
                {
                    for (int iter = 0; iter < 10; iter++)
                    {
                        checker(ctx.Reader(), domain);
                    }
                }
            }
        }
    }

    private static BytesRef FixedWidthTerm(long value)
    {
        // offset keeps the string width fixed so ordinal order matches value order
        return new BytesRef(Convert.ToString(1000000L + value));
    }

    /// <summary>
    /// Verifies the {@link TwoPhaseIterator#docIDRunEnd()} contract: every doc in a reported run
    /// {@code [docID, runEnd)} truly matches, the call does not move the approximation, and outside
    /// runs {@link TwoPhaseIterator#matches()} agrees with brute force.
    /// </summary>
    private static void AssertDocIDRunEnds(TwoPhaseIterator tpi, FixedBitSet expected, int maxDoc)
    {
        DocIdSetIterator approx = tpi.Approximation();
        for (int doc = approx.NextDoc(); doc != NO_MORE_DOCS;)
        {
            int runEnd = tpi.DocIDRunEnd();
            AssertEquals("docIDRunEnd() must not move the approximation", doc, approx.DocID());
            AssertTrue("docIDRunEnd() " + runEnd + " is below the current doc " + doc, runEnd >= doc);
            AssertTrue("docIDRunEnd() " + runEnd + " is beyond maxDoc " + maxDoc, runEnd <= maxDoc);
            for (int d = doc; d < runEnd; d++)
            {
                AssertTrue("doc " + d + " in reported run [" + doc + ", " + runEnd + ") is not a true match", expected.Get(d));
            }

            if (runEnd > doc)
            {
                doc = approx.Advance(runEnd);
            }
            else
            {
                AssertEquals("matches() disagrees with brute force on doc " + doc, expected.Get(doc), tpi.Matches());
                doc = approx.NextDoc();
            }
        }
    }
}