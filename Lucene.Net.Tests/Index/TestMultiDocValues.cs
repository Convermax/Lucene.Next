using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Index;
public class TestMultiDocValues : LuceneTestCase
{
    public virtual void TestNumerics()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = new NumericDocValuesField("numbers", 0);
        doc.Add(field);
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(Random(), null);
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        int numDocs = TEST_NIGHTLY ? AtLeast(500) : AtLeast(50);
        for (int i = 0; i < numDocs; i++)
        {
            field.SetLongValue(Random().NextLong());
            iw.AddDocument(doc);
            if (Random().NextInt(17) == 0)
            {
                iw.Commit();
            }
        }

        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ir2 = iw.GetReader();
        LeafReader merged = GetOnlyLeafReader(ir2);
        iw.Dispose();
        NumericDocValues multi = MultiDocValues.GetNumericValues(ir, "numbers");
        NumericDocValues single = merged.GetNumericDocValues("numbers");
        for (int i = 0; i < numDocs; i++)
        {
            AssertEquals(i, multi.NextDoc());
            AssertEquals(i, single.NextDoc());
            AssertEquals(single.LongValue(), multi.LongValue());
        }

        TestRandomAdvance(merged.GetNumericDocValues("numbers"), MultiDocValues.GetNumericValues(ir, "numbers"));
        TestRandomAdvanceExact(merged.GetNumericDocValues("numbers"), MultiDocValues.GetNumericValues(ir, "numbers"), merged.MaxDoc());
        ir.Dispose();
        ir2.Dispose();
        dir.Dispose();
    }

    public virtual void TestBinary()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = new BinaryDocValuesField("bytes", new BytesRef());
        doc.Add(field);
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(Random(), null);
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        int numDocs = TEST_NIGHTLY ? AtLeast(500) : AtLeast(50);
        for (int i = 0; i < numDocs; i++)
        {
            BytesRef @ref = new BytesRef(TestUtil.RandomUnicodeString(Random()));
            field.SetBytesValue(@ref);
            iw.AddDocument(doc);
            if (Random().NextInt(17) == 0)
            {
                iw.Commit();
            }
        }

        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ir2 = iw.GetReader();
        LeafReader merged = GetOnlyLeafReader(ir2);
        iw.Dispose();
        BinaryDocValues multi = MultiDocValues.GetBinaryValues(ir, "bytes");
        BinaryDocValues single = merged.GetBinaryDocValues("bytes");
        for (int i = 0; i < numDocs; i++)
        {
            AssertEquals(i, multi.NextDoc());
            AssertEquals(i, single.NextDoc());
            BytesRef expected = BytesRef.DeepCopyOf(single.BinaryValue());
            BytesRef actual = multi.BinaryValue();
            AssertEquals(expected, actual);
        }

        TestRandomAdvance(merged.GetBinaryDocValues("bytes"), MultiDocValues.GetBinaryValues(ir, "bytes"));
        TestRandomAdvanceExact(merged.GetBinaryDocValues("bytes"), MultiDocValues.GetBinaryValues(ir, "bytes"), merged.MaxDoc());
        ir.Dispose();
        ir2.Dispose();
        dir.Dispose();
    }

    public virtual void TestSorted()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = new SortedDocValuesField("bytes", new BytesRef());
        doc.Add(field);
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(Random(), null);
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        int numDocs = TEST_NIGHTLY ? AtLeast(500) : AtLeast(50);
        for (int i = 0; i < numDocs; i++)
        {
            BytesRef @ref = new BytesRef(TestUtil.RandomUnicodeString(Random()));
            field.SetBytesValue(@ref);
            if (Random().NextInt(7) == 0)
            {
                iw.AddDocument(new Org.Apache.Lucene.Document.Document());
            }

            iw.AddDocument(doc);
            if (Random().NextInt(17) == 0)
            {
                iw.Commit();
            }
        }

        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ir2 = iw.GetReader();
        LeafReader merged = GetOnlyLeafReader(ir2);
        iw.Dispose();
        SortedDocValues multi = MultiDocValues.GetSortedValues(ir, "bytes");
        SortedDocValues single = merged.GetSortedDocValues("bytes");
        AssertEquals(single.GetValueCount(), multi.GetValueCount());
        while (true)
        {
            AssertEquals(single.NextDoc(), multi.NextDoc());
            if (single.DocID() == NO_MORE_DOCS)
            {
                break;
            }

            // check value
            BytesRef expected = BytesRef.DeepCopyOf(single.LookupOrd(single.OrdValue()));
            BytesRef actual = multi.LookupOrd(multi.OrdValue());
            AssertEquals(expected, actual);
            // check ord
            AssertEquals(single.OrdValue(), multi.OrdValue());
        }

        TestRandomAdvance(merged.GetSortedDocValues("bytes"), MultiDocValues.GetSortedValues(ir, "bytes"));
        TestRandomAdvanceExact(merged.GetSortedDocValues("bytes"), MultiDocValues.GetSortedValues(ir, "bytes"), merged.MaxDoc());
        ir.Dispose();
        ir2.Dispose();
        dir.Dispose();
    }

    // tries to make more dups than testSorted
    public virtual void TestSortedWithLotsOfDups()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = new SortedDocValuesField("bytes", new BytesRef());
        doc.Add(field);
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(Random(), null);
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        int numDocs = TEST_NIGHTLY ? AtLeast(500) : AtLeast(50);
        for (int i = 0; i < numDocs; i++)
        {
            BytesRef @ref = new BytesRef(TestUtil.RandomSimpleString(Random(), 2));
            field.SetBytesValue(@ref);
            iw.AddDocument(doc);
            if (Random().NextInt(17) == 0)
            {
                iw.Commit();
            }
        }

        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ir2 = iw.GetReader();
        LeafReader merged = GetOnlyLeafReader(ir2);
        iw.Dispose();
        SortedDocValues multi = MultiDocValues.GetSortedValues(ir, "bytes");
        SortedDocValues single = merged.GetSortedDocValues("bytes");
        AssertEquals(single.GetValueCount(), multi.GetValueCount());
        for (int i = 0; i < numDocs; i++)
        {
            AssertEquals(i, multi.NextDoc());
            AssertEquals(i, single.NextDoc());
            // check ord
            AssertEquals(single.OrdValue(), multi.OrdValue());
            // check ord value
            BytesRef expected = BytesRef.DeepCopyOf(single.LookupOrd(single.OrdValue()));
            BytesRef actual = multi.LookupOrd(multi.OrdValue());
            AssertEquals(expected, actual);
        }

        TestRandomAdvance(merged.GetSortedDocValues("bytes"), MultiDocValues.GetSortedValues(ir, "bytes"));
        TestRandomAdvanceExact(merged.GetSortedDocValues("bytes"), MultiDocValues.GetSortedValues(ir, "bytes"), merged.MaxDoc());
        ir.Dispose();
        ir2.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortedSet()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(Random(), null);
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        int numDocs = TEST_NIGHTLY ? AtLeast(500) : AtLeast(50);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int numValues = Random().NextInt(5);
            for (int j = 0; j < numValues; j++)
            {
                doc.Add(new SortedSetDocValuesField("bytes", new BytesRef(TestUtil.RandomUnicodeString(Random()))));
            }

            iw.AddDocument(doc);
            if (Random().NextInt(17) == 0)
            {
                iw.Commit();
            }
        }

        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ir2 = iw.GetReader();
        LeafReader merged = GetOnlyLeafReader(ir2);
        iw.Dispose();
        SortedSetDocValues multi = MultiDocValues.GetSortedSetValues(ir, "bytes");
        SortedSetDocValues single = merged.GetSortedSetDocValues("bytes");
        if (multi == null)
        {
            AssertNull(single);
        }
        else
        {
            AssertEquals(single.GetValueCount(), multi.GetValueCount());
            // check values
            for (long i = 0; i < single.GetValueCount(); i++)
            {
                BytesRef expected = BytesRef.DeepCopyOf(single.LookupOrd(i));
                BytesRef actual = multi.LookupOrd(i);
                AssertEquals(expected, actual);
            }

            // check ord list
            while (true)
            {
                int docID = single.NextDoc();
                AssertEquals(docID, multi.NextDoc());
                if (docID == NO_MORE_DOCS)
                {
                    break;
                }

                AssertEquals(single.DocValueCount(), multi.DocValueCount());
                for (int i = 0; i < single.DocValueCount(); i++)
                {
                    AssertEquals(single.NextOrd(), multi.NextOrd());
                }
            }
        }

        TestRandomAdvance(merged.GetSortedSetDocValues("bytes"), MultiDocValues.GetSortedSetValues(ir, "bytes"));
        TestRandomAdvanceExact(merged.GetSortedSetDocValues("bytes"), MultiDocValues.GetSortedSetValues(ir, "bytes"), merged.MaxDoc());
        ir.Dispose();
        ir2.Dispose();
        dir.Dispose();
    }

    // tries to make more dups than testSortedSet
    public virtual void TestSortedSetWithDups()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(Random(), null);
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        int numDocs = TEST_NIGHTLY ? AtLeast(500) : AtLeast(50);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int numValues = Random().NextInt(5);
            for (int j = 0; j < numValues; j++)
            {
                doc.Add(new SortedSetDocValuesField("bytes", new BytesRef(TestUtil.RandomSimpleString(Random(), 2))));
            }

            iw.AddDocument(doc);
            if (Random().NextInt(17) == 0)
            {
                iw.Commit();
            }
        }

        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ir2 = iw.GetReader();
        LeafReader merged = GetOnlyLeafReader(ir2);
        iw.Dispose();
        SortedSetDocValues multi = MultiDocValues.GetSortedSetValues(ir, "bytes");
        SortedSetDocValues single = merged.GetSortedSetDocValues("bytes");
        if (multi == null)
        {
            AssertNull(single);
        }
        else
        {
            AssertEquals(single.GetValueCount(), multi.GetValueCount());
            // check values
            for (long i = 0; i < single.GetValueCount(); i++)
            {
                BytesRef expected = BytesRef.DeepCopyOf(single.LookupOrd(i));
                BytesRef actual = multi.LookupOrd(i);
                AssertEquals(expected, actual);
            }

            // check ord list
            while (true)
            {
                int docID = single.NextDoc();
                AssertEquals(docID, multi.NextDoc());
                if (docID == NO_MORE_DOCS)
                {
                    break;
                }

                AssertEquals(single.DocValueCount(), multi.DocValueCount());
                for (int i = 0; i < single.DocValueCount(); i++)
                {
                    AssertEquals(single.NextOrd(), multi.NextOrd());
                }
            }
        }

        TestRandomAdvance(merged.GetSortedSetDocValues("bytes"), MultiDocValues.GetSortedSetValues(ir, "bytes"));
        TestRandomAdvanceExact(merged.GetSortedSetDocValues("bytes"), MultiDocValues.GetSortedSetValues(ir, "bytes"), merged.MaxDoc());
        ir.Dispose();
        ir2.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortedNumeric()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(Random(), null);
        iwc.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);
        int numDocs = TEST_NIGHTLY ? AtLeast(500) : AtLeast(50);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int numValues = Random().NextInt(5);
            for (int j = 0; j < numValues; j++)
            {
                doc.Add(new SortedNumericDocValuesField("nums", TestUtil.NextLong(Random(), long.MinValue, long.MaxValue)));
            }

            iw.AddDocument(doc);
            if (Random().NextInt(17) == 0)
            {
                iw.Commit();
            }
        }

        Org.Apache.Lucene.Index.DirectoryReader ir = iw.GetReader();
        iw.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader ir2 = iw.GetReader();
        LeafReader merged = GetOnlyLeafReader(ir2);
        iw.Dispose();
        SortedNumericDocValues multi = MultiDocValues.GetSortedNumericValues(ir, "nums");
        SortedNumericDocValues single = merged.GetSortedNumericDocValues("nums");
        if (multi == null)
        {
            AssertNull(single);
        }
        else
        {
            // check values
            for (int i = 0; i < numDocs; i++)
            {
                if (i > single.DocID())
                {
                    AssertEquals(single.NextDoc(), multi.NextDoc());
                }

                if (i == single.DocID())
                {
                    AssertEquals(single.DocValueCount(), multi.DocValueCount());
                    for (int j = 0; j < single.DocValueCount(); j++)
                    {
                        AssertEquals(single.NextValue(), multi.NextValue());
                    }
                }
            }
        }

        TestRandomAdvance(merged.GetSortedNumericDocValues("nums"), MultiDocValues.GetSortedNumericValues(ir, "nums"));
        TestRandomAdvanceExact(merged.GetSortedNumericDocValues("nums"), MultiDocValues.GetSortedNumericValues(ir, "nums"), merged.MaxDoc());
        ir.Dispose();
        ir2.Dispose();
        dir.Dispose();
    }

    private void TestRandomAdvance(DocIdSetIterator iter1, DocIdSetIterator iter2)
    {
        AssertEquals(-1, iter1.DocID());
        AssertEquals(-1, iter2.DocID());
        while (iter1.DocID() != NO_MORE_DOCS)
        {
            if (Random().NextBoolean())
            {
                AssertEquals(iter1.NextDoc(), iter2.NextDoc());
            }
            else
            {
                int target = iter1.DocID() + TestUtil.NextInt(Random(), 1, 100);
                AssertEquals(iter1.Advance(target), iter2.Advance(target));
            }
        }
    }

    private void TestRandomAdvanceExact(DocValuesIterator iter1, DocValuesIterator iter2, int maxDoc)
    {
        for (int target = Random().NextInt(Math.Min(maxDoc, 10)); target < maxDoc; target += Random().NextInt(10))
        {
            bool exists1 = iter1.AdvanceExact(target);
            bool exists2 = iter2.AdvanceExact(target);
            AssertEquals(exists1, exists2);
        }
    }
}