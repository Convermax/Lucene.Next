using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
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

namespace Lucene.Misc.Index;
public class TestIndexRearranger : LuceneTestCase
{
    /// <summary>
    /// Use {@link LiveToLiveSelector} and {@link DeleteToLiveSelector} to rearrange the index into 2
    /// segments:
    /// 
    /// <p>segment 0: (ord = 0, live = true), (ord = 2, live = true)
    /// 
    /// <p>segment 1: (ord = 3, live = true), (ord = 5, live = true)
    /// 
    /// <p>The documents with ord 1 and 4 have now been lost, since they were not selected to be in the
    /// rearranged index. All documents that were selected are now considered live.
    /// 
    /// <p>Next, we apply the deletions specified by {@link DeleteSelector}:
    /// 
    /// <p>segment 0: (ord = 0, live = true), (ord = 2, live = false)
    /// 
    /// <p>segment 1: (ord = 3, live = true), (ord = 5, live = false)
    /// 
    /// <p>The documents with ord 2 and 5 have been marked for deletion. Documents 1 and 4 would have
    /// also been marked if they were present.
    /// </summary>
    public virtual void TestLiveDeleteCombinations()
    {
        Lucene.Store.Directory inputDir = NewDirectory();
        CreateIndex(inputDir);
        Lucene.Store.Directory outputDir = NewDirectory();
        IndexRearranger rearranger = new IndexRearranger(inputDir, outputDir, GetIndexWriterConfig(), new List<IndexRearranger.DocumentSelector> { new TestIndexRearranger.LiveToLiveSelector(), new TestIndexRearranger.DeleteToLiveSelector() }, new TestIndexRearranger.DeleteSelector());
        rearranger.Execute();
        IndexReader reader = DirectoryReader.Open(outputDir);
        AssertEquals(2, reader.Leaves().Count);
        LeafReader segment1 = reader.Leaves()[0].Reader();
        AssertEquals(1, segment1.NumDocs());
        AssertEquals(2, segment1.MaxDoc());
        Bits liveDocs = segment1.GetLiveDocs();
        AssertNotNull(liveDocs);
        NumericDocValues numericDocValues = segment1.GetNumericDocValues("ord");
        AssertNotNull(numericDocValues);
        AssertTrue(numericDocValues.AdvanceExact(0));
        AssertTrue(liveDocs[0]);
        AssertEquals(0, numericDocValues.LongValue());
        AssertTrue(numericDocValues.AdvanceExact(1));
        AssertFalse(liveDocs[1]);
        AssertEquals(2, numericDocValues.LongValue());
        LeafReader segment2 = reader.Leaves()[1].Reader();
        AssertEquals(1, segment2.NumDocs());
        AssertEquals(2, segment2.MaxDoc());
        liveDocs = segment1.GetLiveDocs();
        AssertNotNull(liveDocs);
        numericDocValues = segment2.GetNumericDocValues("ord");
        AssertNotNull(numericDocValues);
        AssertTrue(liveDocs[0]);
        AssertTrue(numericDocValues.AdvanceExact(0));
        AssertEquals(3, numericDocValues.LongValue());
        AssertFalse(liveDocs[1]);
        AssertTrue(numericDocValues.AdvanceExact(1));
        AssertEquals(5, numericDocValues.LongValue());
        reader.Dispose();
        inputDir.Dispose();
        outputDir.Dispose();
    }

    /// <summary>
    /// This test arrives at an empty rearranged index by using the same selector for creating segments
    /// and applying deletes.
    /// </summary>
    public virtual void TestDeleteEverything()
    {
        Lucene.Store.Directory inputDir = NewDirectory();
        CreateIndex(inputDir);
        Lucene.Store.Directory outputDir = NewDirectory();
        IndexRearranger rearranger = new IndexRearranger(inputDir, outputDir, GetIndexWriterConfig(), new List<IndexRearranger.DocumentSelector> { new TestIndexRearranger.LiveToLiveSelector() }, new TestIndexRearranger.LiveToLiveSelector());
        rearranger.Execute();
        IndexReader reader = DirectoryReader.Open(outputDir);
        AssertEquals(0, reader.Leaves().Count);
        reader.Dispose();
        inputDir.Dispose();
        outputDir.Dispose();
    }

    /// <summary>
    /// Don't pass a deletes selector, all selected docs will be live.
    /// </summary>
    public virtual void TestDeleteNothing()
    {
        Lucene.Store.Directory inputDir = NewDirectory();
        CreateIndex(inputDir);
        Lucene.Store.Directory outputDir = NewDirectory();
        IndexRearranger rearranger = new IndexRearranger(inputDir, outputDir, GetIndexWriterConfig(), new List<IndexRearranger.DocumentSelector> { new TestIndexRearranger.LiveToLiveSelector(), new TestIndexRearranger.DeleteToLiveSelector() });
        rearranger.Execute();
        IndexReader reader = DirectoryReader.Open(outputDir);
        AssertEquals(2, reader.Leaves().Count);
        LeafReader segment1 = reader.Leaves()[0].Reader();
        AssertEquals(2, segment1.NumDocs());
        AssertEquals(2, segment1.MaxDoc());
        Bits liveDocs = segment1.GetLiveDocs();
        AssertNull(liveDocs);
        NumericDocValues numericDocValues = segment1.GetNumericDocValues("ord");
        AssertNotNull(numericDocValues);
        AssertTrue(numericDocValues.AdvanceExact(0));
        AssertEquals(0, numericDocValues.LongValue());
        AssertTrue(numericDocValues.AdvanceExact(1));
        AssertEquals(2, numericDocValues.LongValue());
        LeafReader segment2 = reader.Leaves()[1].Reader();
        AssertEquals(2, segment2.NumDocs());
        AssertEquals(2, segment2.MaxDoc());
        liveDocs = segment1.GetLiveDocs();
        AssertNull(liveDocs);
        numericDocValues = segment2.GetNumericDocValues("ord");
        AssertNotNull(numericDocValues);
        AssertTrue(numericDocValues.AdvanceExact(0));
        AssertEquals(3, numericDocValues.LongValue());
        AssertTrue(numericDocValues.AdvanceExact(1));
        AssertEquals(5, numericDocValues.LongValue());
        reader.Dispose();
        inputDir.Dispose();
        outputDir.Dispose();
    }

    private static Lucene.Index.IndexWriterConfig GetIndexWriterConfig()
    {
        return new Lucene.Index.IndexWriterConfig(null).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetMergePolicy(NoMergePolicy.INSTANCE).SetIndexSort(new Sort(new SortField("ord", SortField.Type.INT)));
    }

    private static void CreateIndex(Lucene.Store.Directory dir)
    {
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, GetIndexWriterConfig());
        for (int i = 0; i < 6; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("ord", i));
            if (i % 2 == 1)
            {
                doc.Add(new StringField("delete", new BytesRef("yes"), Field.Store.YES));
            }

            w.AddDocument(doc);
            if (i % 2 == 1)
            {
                w.DeleteDocuments(new Term("delete", "yes"));
                w.Commit();
            }
        }

        AssertCreatedIndex(dir);
        w.Dispose();
    }

    private static void AssertCreatedIndex(Lucene.Store.Directory dir)
    {
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(3, reader.Leaves().Count);
        for (int i = 0; i < 3; i++)
        {
            LeafReader segmentReader = reader.Leaves()[i].Reader();
            AssertEquals(1, segmentReader.NumDocs());
            AssertEquals(2, segmentReader.MaxDoc());
            Bits liveDocs = segmentReader.GetLiveDocs();
            AssertNotNull(liveDocs);
            AssertTrue(liveDocs[0]);
            AssertFalse(liveDocs[1]);
            NumericDocValues ord = segmentReader.GetNumericDocValues("ord");
            AssertNotNull(ord);
            AssertTrue(ord.AdvanceExact(0));
            AssertEquals(2 * i, ord.LongValue());
            AssertTrue(ord.AdvanceExact(1));
            AssertEquals(2 * i + 1, ord.LongValue());
        }

        reader.Dispose();
    }

    private class LiveToLiveSelector : IndexRearranger.DocumentSelector
    {
        public virtual Lucene.Util.BitSet GetFilteredDocs(CodecReader reader)
        {
            FixedBitSet filteredSet = new FixedBitSet(reader.MaxDoc());
            NumericDocValues numericDocValues = reader.GetNumericDocValues("ord");
            if (!(numericDocValues != null))
                Debug.Fail("numericDocValues!=null");
            for (int docid = 0; docid < reader.MaxDoc(); docid++)
            {
                if (numericDocValues.AdvanceExact(docid) && DummyArrays.AsList(0, 2).Contains((int)(numericDocValues.LongValue())))
                {
                    filteredSet.Set(docid);
                }
            }

            return filteredSet;
        }
    }

    private class DeleteToLiveSelector : IndexRearranger.DocumentSelector
    {
        public virtual Lucene.Util.BitSet GetFilteredDocs(CodecReader reader)
        {
            FixedBitSet filteredSet = new FixedBitSet(reader.MaxDoc());
            NumericDocValues numericDocValues = reader.GetNumericDocValues("ord");
            if (!(numericDocValues != null))
                Debug.Fail("numericDocValues!=null");
            for (int docid = 0; docid < reader.MaxDoc(); docid++)
            {
                if (numericDocValues.AdvanceExact(docid) && DummyArrays.AsList(3, 5).Contains((int)(numericDocValues.LongValue())))
                {
                    filteredSet.Set(docid);
                }
            }

            return filteredSet;
        }
    }

    private class DeleteSelector : IndexRearranger.DocumentSelector
    {
        public virtual Lucene.Util.BitSet GetFilteredDocs(CodecReader reader)
        {
            FixedBitSet filteredSet = new FixedBitSet(reader.MaxDoc());
            NumericDocValues numericDocValues = reader.GetNumericDocValues("ord");
            if (!(numericDocValues != null))
                Debug.Fail("numericDocValues!=null");
            for (int docid = 0; docid < reader.MaxDoc(); docid++)
            {
                if (numericDocValues.AdvanceExact(docid) && DummyArrays.AsList(1, 2, 4, 5).Contains((int)(numericDocValues.LongValue())))
                {
                    filteredSet.Set(docid);
                }
            }

            return filteredSet;
        }
    }
}