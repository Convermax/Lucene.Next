using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.CheckIndex.Status;
using static Org.Apache.Lucene.Index.TermsEnum;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Tests.Index;
public abstract class BaseDocValuesFormatTestCase : LegacyBaseDocValuesFormatTestCase
{
    /// <summary>
    /// Override and return {@code false} if the {@link DocValuesSkipper} produced by this format
    /// sometimes returns documents in {@link DocValuesSkipper#minDocID(int)} or {@link
    /// DocValuesSkipper#maxDocID(int)} that may not have a value.
    /// </summary>
    protected virtual bool SkipperHasAccurateDocBounds()
    {
        return true;
    }

    /// <summary>
    /// Override and return {@code false} if the {@link DocValuesSkipper} produced by this format
    /// sometimes returns values in {@link DocValuesSkipper#minValue(int)} or {@link
    /// DocValuesSkipper#maxValue(int)} that none of the documents in the range have.
    /// </summary>
    protected virtual bool SkipperHasAccurateValueBounds()
    {
        return true;
    }

    public virtual void TestSortedMergeAwayAllValuesWithSkipper()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(SortedDocValuesField.IndexedField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedDocValues dv = GetOnlyLeafReader(ireader).GetSortedDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        Org.Apache.Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        AssertFalse(termsEnum.SeekExact(new BytesRef("lucene")));
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef("lucene")));
        AssertEquals(-1, dv.LookupTerm(new BytesRef("lucene")));
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetMergeAwayAllValuesWithSkipper()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(SortedSetDocValuesField.IndexedField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(0, dv.GetValueCount());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        Org.Apache.Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        AssertFalse(termsEnum.SeekExact(new BytesRef("lucene")));
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef("lucene")));
        AssertEquals(-1, dv.LookupTerm(new BytesRef("lucene")));
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestNumberMergeAwayAllValuesWithSkipper()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(NumericDocValuesField.IndexedField("field", 5));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        NumericDocValues dv = GetOnlyLeafReader(ireader).GetNumericDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedNumberMergeAwayAllValuesWithSkipper()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(SortedNumericDocValuesField.IndexedField("field", 5));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedNumericDocValues dv = GetOnlyLeafReader(ireader).GetSortedNumericDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        ireader.Dispose();
        directory.Dispose();
    }

    // same as testSortedMergeAwayAllValues but on more than 1024 docs to have sparse encoding on
    public virtual void TestSortedMergeAwayAllValuesLargeSegmentWithSkipper()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(SortedDocValuesField.IndexedField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Org.Apache.Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedDocValues dv = GetOnlyLeafReader(ireader).GetSortedDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        Org.Apache.Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        AssertFalse(termsEnum.SeekExact(new BytesRef("lucene")));
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef("lucene")));
        AssertEquals(-1, dv.LookupTerm(new BytesRef("lucene")));
        ireader.Dispose();
        directory.Dispose();
    }

    // same as testSortedSetMergeAwayAllValues but on more than 1024 docs to have sparse encoding on
    public virtual void TestSortedSetMergeAwayAllValuesLargeSegmentWithSkipper()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(SortedSetDocValuesField.IndexedField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Org.Apache.Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        Org.Apache.Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        AssertFalse(termsEnum.SeekExact(new BytesRef("lucene")));
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef("lucene")));
        AssertEquals(-1, dv.LookupTerm(new BytesRef("lucene")));
        ireader.Dispose();
        directory.Dispose();
    }

    // same as testNumericMergeAwayAllValues but on more than 1024 docs to have sparse encoding on
    public virtual void TestNumericMergeAwayAllValuesLargeSegmentWithSkipper()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(NumericDocValuesField.IndexedField("field", 42L));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Org.Apache.Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        NumericDocValues dv = GetOnlyLeafReader(ireader).GetNumericDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        ireader.Dispose();
        directory.Dispose();
    }

    // same as testSortedNumericMergeAwayAllValues but on more than 1024 docs to have sparse encoding
    // on
    public virtual void TestSortedNumericMergeAwayAllValuesLargeSegmentWithSkipper()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(SortedNumericDocValuesField.IndexedField("field", 42L));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Org.Apache.Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedNumericDocValues dv = GetOnlyLeafReader(ireader).GetSortedNumericDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        DocValuesSkipper skipper = GetOnlyLeafReader(ireader).GetDocValuesSkipper("field");
        AssertEquals(0, skipper.DocCount());
        skipper.Advance(0);
        AssertEquals(NO_MORE_DOCS, skipper.MinDocID(0));
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestNumericDocValuesWithSkipperSmall()
    {
        DoTestNumericDocValuesWithSkipper(Random().NextInt(1, 1000));
    }

    public virtual void TestNumericDocValuesWithSkipperMedium()
    {
        DoTestNumericDocValuesWithSkipper(Random().NextInt(1000, 20000));
    }

    public virtual void TestNumericDocValuesWithSkipperBig()
    {
        DoTestNumericDocValuesWithSkipper(Random().NextInt(50000, 100000));
    }

    private void DoTestNumericDocValuesWithSkipper(int totalDocs)
    {
        AssertDocValuesWithSkipper(totalDocs, new AnonymousTestDocValueSkipper());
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

        private readonly NumericDocValues numericDocValues;
        public AnonymousDocValuesWrapper(NumericDocValues numericDocValues)
        {
            this.numericDocValues = numericDocValues;
        }
    }

    private sealed class AnonymousTestDocValueSkipper : TestDocValueSkipper
    {
        public void PopulateDoc(Org.Apache.Lucene.Document.Document doc)
        {
            doc.Add(NumericDocValuesField.IndexedField("test", Random().NextLong()));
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
    }

    public virtual void TestSortedNumericDocValuesWithSkipperSmall()
    {
        DoTestSortedNumericDocValuesWithSkipper(Random().NextInt(1, 1000));
    }

    public virtual void TestSortedNumericDocValuesWithSkipperMedium()
    {
        DoTestSortedNumericDocValuesWithSkipper(Random().NextInt(1000, 20000));
    }

    public virtual void TestSortedNumericDocValuesWithSkipperBig()
    {
        DoTestSortedNumericDocValuesWithSkipper(Random().NextInt(50000, 100000));
    }

    private void DoTestSortedNumericDocValuesWithSkipper(int totalDocs)
    {
        AssertDocValuesWithSkipper(totalDocs, new AnonymousTestDocValueSkipper1());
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

        private readonly SortedNumericDocValues sortedNumericDocValues;
        public AnonymousDocValuesWrapper1(SortedNumericDocValues sortedNumericDocValues)
        {
            this.sortedNumericDocValues = sortedNumericDocValues;
        }
    }

    private sealed class AnonymousTestDocValueSkipper1 : TestDocValueSkipper
    {
        public void PopulateDoc(Org.Apache.Lucene.Document.Document doc)
        {
            for (int j = 0; j < Random().NextInt(1, 5); j++)
            {
                doc.Add(SortedNumericDocValuesField.IndexedField("test", Random().NextLong()));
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
    }

    public virtual void TestSortedDocValuesWithSkipperSmall()
    {
        DoTestSortedDocValuesWithSkipper(Random().NextInt(1, 1000));
    }

    public virtual void TestSortedDocValuesWithSkipperMedium()
    {
        DoTestSortedDocValuesWithSkipper(Random().NextInt(1000, 20000));
    }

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

        private readonly SortedDocValues sortedDocValues;
        public AnonymousDocValuesWrapper2(SortedDocValues sortedDocValues)
        {
            this.sortedDocValues = sortedDocValues;
        }
    }

    private sealed class AnonymousTestDocValueSkipper2 : TestDocValueSkipper
    {
        public void PopulateDoc(Org.Apache.Lucene.Document.Document doc)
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
        DoTestSortedSetDocValuesWithSkipper(Random().NextInt(10000, 20000));
    }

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

        private readonly SortedSetDocValues sortedSetDocValues;
        public AnonymousDocValuesWrapper3(SortedSetDocValues sortedSetDocValues)
        {
            this.sortedSetDocValues = sortedSetDocValues;
        }
    }

    private sealed class AnonymousTestDocValueSkipper3 : TestDocValueSkipper
    {
        public void PopulateDoc(Org.Apache.Lucene.Document.Document doc)
        {
            for (int j = 0; j < Random().NextInt(1, 5); j++)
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
            case 1:
                booleanSupplier = (() => Random().NextBoolean());
            case 2:
                booleanSupplier = (() => Random().NextBoolean() && Random().NextBoolean());
            default:
                throw new InvalidOperationException();
                break;
        }

        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        int numDocs = 0;
        for (int i = 0; i < totalDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
            System.IO.Stream infoStream = new System.IO.Stream(bos, false, UTF_8);
            Org.Apache.Lucene.Index.CheckIndex.Status.DocValuesStatus status = CheckIndex.TestDocValues((CodecReader)(reader), infoStream, true);
            if (status.error != null)
            {
                throw new Exception(status.error);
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
        while (true)
        {
            int previousMaxDoc = skipper.MaxDocID(0);
            skipper.Advance(previousMaxDoc + 1);
            AssertTrue(skipper.MinDocID(0) > previousMaxDoc);
            if (SkipperHasAccurateDocBounds())
            {
                AssertEquals(iterator.DocID(), skipper.MinDocID(0));
            }
            else
            {
                AssertTrue("Expected: " + iterator.DocID() + " but got " + skipper.MinDocID(0), skipper.MinDocID(0) <= iterator.DocID());
            }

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
                iterator.Advance(iterator.DocID() + 1);
            }

            if (SkipperHasAccurateDocBounds())
            {
                AssertEquals(maxDoc, skipper.MaxDocID(0));
            }
            else
            {
                AssertTrue("Expected: " + maxDoc + " but got " + skipper.MaxDocID(0), skipper.MaxDocID(0) >= maxDoc);
            }

            if (SkipperHasAccurateValueBounds())
            {
                AssertEquals(minVal, skipper.MinValue(0));
                AssertEquals(maxVal, skipper.MaxValue(0));
            }
            else
            {
                AssertTrue("Expected: " + minVal + " but got " + skipper.MinValue(0), minVal >= skipper.MinValue(0));
                AssertTrue("Expected: " + maxVal + " but got " + skipper.MaxValue(0), maxVal <= skipper.MaxValue(0));
            }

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
        void PopulateDoc(Org.Apache.Lucene.Document.Document doc);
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
    }

    public virtual void TestMismatchedFields()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w1 = new Org.Apache.Lucene.Index.IndexWriter(dir1, NewIndexWriterConfig());
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("binary", new BytesRef("lucene")));
        doc.Add(new NumericDocValuesField("numeric", 0L));
        doc.Add(new SortedDocValuesField("sorted", new BytesRef("search")));
        doc.Add(new SortedNumericDocValuesField("sorted_numeric", 1L));
        doc.Add(new SortedSetDocValuesField("sorted_set", new BytesRef("engine")));
        w1.AddDocument(doc);
        Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w2 = new Org.Apache.Lucene.Index.IndexWriter(dir2, NewIndexWriterConfig().SetMergeScheduler(new SerialMergeScheduler()));
        w2.AddDocument(doc);
        w2.Commit();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w1);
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
}