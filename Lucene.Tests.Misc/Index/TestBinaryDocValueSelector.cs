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
public class TestBinaryDocValueSelector : LuceneTestCase
{
    public virtual void TestRearrangeUsingBinaryDocValueSelector()
    {
        Lucene.Store.Directory srcDir = NewDirectory();
        CreateIndex(100, 10, srcDir);
        AssertSequentialIndex(srcDir, 100, 10);
        Lucene.Store.Directory inputDir = NewDirectory();
        CreateIndex(100, 4, inputDir);
        AssertSequentialIndex(inputDir, 100, 4);
        Lucene.Store.Directory outputDir = NewDirectory();
        IndexRearranger rearranger = new IndexRearranger(inputDir, outputDir, GetIndexWriterConfig(), BinaryDocValueSelector.CreateLiveSelectorsFromIndex("textOrd", srcDir), BinaryDocValueSelector.CreateDeleteSelectorFromIndex("textOrd", srcDir));
        rearranger.Execute();
        AssertSequentialIndex(outputDir, 100, 10);
        outputDir.Dispose();
        inputDir.Dispose();
        srcDir.Dispose();
    }

    public virtual void TestDocumentWithoutKey()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null).SetMergePolicy(NoMergePolicy.INSTANCE)))
            {
                Lucene.Document.Document withKey = new Lucene.Document.Document();
                withKey.Add(new BinaryDocValuesField("textOrd", new BytesRef("1")));
                w.AddDocument(withKey);
                Lucene.Document.Document withoutKey = new Lucene.Document.Document();
                withoutKey.Add(new StringField("delete", "yes", Field.Store.NO));
                w.AddDocument(withoutKey);
                w.DeleteDocuments(new Term("delete", "yes"));
            }

            InvalidOperationException liveException = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => BinaryDocValueSelector.CreateLiveSelectorsFromIndex("textOrd", dir));
            AssertTrue(liveException.GetMessage().Contains("doesn't have key textOrd"));

            InvalidOperationException deleteException = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => BinaryDocValueSelector.CreateDeleteSelectorFromIndex("textOrd", dir));
            AssertTrue(deleteException.GetMessage().Contains("doesn't have key textOrd"));
        }
    }

    private static void AssertSequentialIndex(Lucene.Store.Directory dir, int docNum, int segNum)
    {
        IndexReader reader = DirectoryReader.Open(dir);
        long lastOrd = -1;
        for (int i = 0; i < segNum; i++)
        {
            LeafReader leafReader = reader.Leaves()[i].Reader();
            NumericDocValues numericDocValues = leafReader.GetNumericDocValues("ord");
            Bits liveDocs = leafReader.GetLiveDocs();
            AssertNotNull(liveDocs);
            for (int doc = 0; doc < leafReader.MaxDoc(); doc++)
            {
                AssertTrue(numericDocValues.AdvanceExact(doc));
                AssertEquals(numericDocValues.LongValue(), lastOrd + 1);
                lastOrd = numericDocValues.LongValue();
                AssertEquals(liveDocs[doc], lastOrd % 2 != 0);
            }
        }

        AssertEquals(docNum, lastOrd + 1);
        reader.Dispose();
    }

    private static Lucene.Index.IndexWriterConfig GetIndexWriterConfig()
    {
        return new Lucene.Index.IndexWriterConfig(null).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetMergePolicy(NoMergePolicy.INSTANCE).SetIndexSort(new Sort(new SortField("ord", SortField.Type.INT)));
    }

    private static void CreateIndex(int docNum, int segNum, Lucene.Store.Directory dir)
    {
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, GetIndexWriterConfig());
        int docPerSeg = (int)(Math.Ceiling((double)(docNum) / segNum));
        for (int i = 0; i < docNum; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("ord", i));
            doc.Add(new BinaryDocValuesField("textOrd", new BytesRef(Convert.ToString(i))));
            if (i % 2 == 0)
            {
                doc.Add(new StringField("delete", "yes", Field.Store.YES));
            }

            w.AddDocument(doc);
            if (i % docPerSeg == docPerSeg - 1)
            {
                w.DeleteDocuments(new Term("delete", "yes"));
                w.Commit();
            }
        }

        IndexReader reader = DirectoryReader.Open(w);
        AssertEquals(segNum, reader.Leaves().Count);
        reader.Dispose();
        w.Dispose();
    }
}