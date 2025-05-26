using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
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
public class TestPerSegmentDeletes : LuceneTestCase
{
    public virtual void TestDeletes1()
    {
        // IndexWriter.debug2 = System.out;
        Org.Apache.Lucene.Store.Directory dir = new MockDirectoryWrapper(new Random(Random().NextLong()), new ByteBuffersDirectory());
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        iwc.SetMaxBufferedDocs(5000);
        iwc.SetRAMBufferSizeMB(100);
        RangeMergePolicy fsmp = new RangeMergePolicy(false);
        iwc.SetMergePolicy(fsmp);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        for (int x = 0; x < 5; x++)
        {
            writer.AddDocument(DocHelper.CreateDocument(x, "1", 2)); // System.out.println("numRamDocs(" + x + ")" + writer.numRamDocs());
        }

        // System.out.println("commit1");
        writer.Commit();
        AssertEquals(1, writer.CloneSegmentInfos().Count);
        for (int x = 5; x < 10; x++)
        {
            writer.AddDocument(DocHelper.CreateDocument(x, "2", 2)); // System.out.println("numRamDocs(" + x + ")" + writer.numRamDocs());
        }

        // System.out.println("commit2");
        writer.Commit();
        AssertEquals(2, writer.CloneSegmentInfos().Count);
        for (int x = 10; x < 15; x++)
        {
            writer.AddDocument(DocHelper.CreateDocument(x, "3", 2)); // System.out.println("numRamDocs(" + x + ")" + writer.numRamDocs());
        }

        writer.DeleteDocuments(new Term("id", "1"));
        writer.DeleteDocuments(new Term("id", "11"));
        writer.Flush(false, false);
        // deletes are now resolved on flush, so there shouldn't be
        // any deletes after flush
        AssertFalse(writer.HasChangesInRam());
        // get reader flushes pending deletes
        // so there should not be anymore
        IndexReader r1 = DirectoryReader.Open(writer);
        AssertFalse(writer.HasChangesInRam());
        r1.Dispose();
        // delete id:2 from the first segment
        // merge segments 0 and 1
        // which should apply the delete id:2
        writer.DeleteDocuments(new Term("id", "2"));
        writer.Flush(false, false);
        fsmp = (RangeMergePolicy)(writer.GetConfig().GetMergePolicy());
        fsmp.doMerge = true;
        fsmp.start = 0;
        fsmp.length = 2;
        writer.MaybeMerge();
        AssertEquals(2, writer.CloneSegmentInfos().Count);
        // id:2 shouldn't exist anymore because
        // it's been applied in the merge and now it's gone
        IndexReader r2 = DirectoryReader.Open(writer);
        int[] id2docs = ToDocsArray(new Term("id", "2"), null, r2);
        AssertTrue(id2docs == null);
        r2.Dispose();
        /*
         // added docs are in the ram buffer
         for (int x = 15; x < 20; x++) {
         writer.addDocument(TestIndexWriterReader.createDocument(x, "4", 2));
         System.out.println("numRamDocs(" + x + ")" + writer.numRamDocs());
         }
         assertTrue(writer.numRamDocs() > 0);
         // delete from the ram buffer
         writer.deleteDocuments(new Term("id", Integer.toString(13)));
         
         Term id3 = new Term("id", Integer.toString(3));
         
         // delete from the 1st segment
         writer.deleteDocuments(id3);
         
         assertTrue(writer.numRamDocs() > 0);
         
         //System.out
         //    .println("segdels1:" + writer.docWriter.deletesToString());
         
         //assertTrue(writer.docWriter.segmentDeletes.size() > 0);
         
         // we cause a merge to happen
         fsmp.doMerge = true;
         fsmp.start = 0;
         fsmp.length = 2;
         System.out.println("maybeMerge "+writer.segmentInfos);
         
         SegmentInfo info0 = writer.segmentInfos.info(0);
         SegmentInfo info1 = writer.segmentInfos.info(1);
         
         writer.maybeMerge();
         System.out.println("maybeMerge after "+writer.segmentInfos);
         // there should be docs in RAM
         assertTrue(writer.numRamDocs() > 0);
         
         // assert we've merged the 1 and 2 segments
         // and still have a segment leftover == 2
         assertEquals(2, writer.segmentInfos.size());
         assertFalse(segThere(info0, writer.segmentInfos));
         assertFalse(segThere(info1, writer.segmentInfos));
         
         //System.out.println("segdels2:" + writer.docWriter.deletesToString());
         
         //assertTrue(writer.docWriter.segmentDeletes.size() > 0);
         
         IndexReader r = writer.getReader();
         IndexReader r1 = r.getSequentialSubReaders()[0];
         printDelDocs(r1.getLiveDocs());
         int[] docs = toDocsArray(id3, null, r);
         System.out.println("id3 docs:"+Arrays.toString(docs));
         // there shouldn't be any docs for id:3
         assertTrue(docs == null);
         r.close();
         
         part2(writer, fsmp);
         */
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// static boolean hasPendingDeletes(SegmentInfos infos) { for (SegmentInfo info : infos) { if
    /// (info.deletes.any()) { return true; } } return false; }
    /// </summary>
    internal virtual void Part2(Org.Apache.Lucene.Index.IndexWriter writer, RangeMergePolicy fsmp)
    {
        for (int x = 20; x < 25; x++)
        {
            writer.AddDocument(DocHelper.CreateDocument(x, "5", 2)); // System.out.println("numRamDocs(" + x + ")" + writer.numRamDocs());
        }

        writer.Flush(false, false);
        for (int x = 25; x < 30; x++)
        {
            writer.AddDocument(DocHelper.CreateDocument(x, "5", 2)); // System.out.println("numRamDocs(" + x + ")" + writer.numRamDocs());
        }

        writer.Flush(false, false);
        Term delterm = new Term("id", "8");
        writer.DeleteDocuments(delterm);
        fsmp.doMerge = true;
        fsmp.start = 1;
        fsmp.length = 2;
        writer.MaybeMerge(); // deletes for info1, the newly created segment from the
    // merge should have no deletes because they were applied in
    // the merge
    // SegmentInfo info1 = writer.segmentInfos.info(1);
    // assertFalse(exists(info1, writer.docWriter.segmentDeletes));
    // System.out.println("infos4:"+writer.segmentInfos);
    // System.out.println("segdels4:" + writer.docWriter.deletesToString());
    }

    internal virtual bool SegThere(SegmentCommitInfo info, SegmentInfos infos)
    {
        foreach (SegmentCommitInfo si in infos)
        {
            if (si.info.name.Equals(info.info.name))
                return true;
        }

        return false;
    }

    public static void PrintDelDocs(Bits bits)
    {
        if (bits == null)
            return;
        for (int x = 0; x < bits.Length(); x++)
        {
            System.@out.Println(x + ":" + bits[x]);
        }
    }

    public virtual int[] ToDocsArray(Term term, Bits bits, IndexReader reader)
    {
        Org.Apache.Lucene.Index.TermsEnum ctermsEnum = MultiTerms.GetTerms(reader, term.field).GetEnumerator();
        if (ctermsEnum.SeekExact(new BytesRef(term.Text())))
        {
            PostingsEnum postingsEnum = TestUtil.Docs(Random(), ctermsEnum, null, PostingsEnum.NONE);
            return ToArray(postingsEnum);
        }

        return null;
    }

    public static int[] ToArray(PostingsEnum postingsEnum)
    {
        int[] docs = new int[0];
        int numDocs = 0;
        while (postingsEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            int docID = postingsEnum.DocID();
            docs = ArrayUtil.Grow(docs, numDocs + 1);
            docs[numDocs + 1] = docID;
        }

        return ArrayUtil.CopyOfSubArray(docs, 0, numDocs);
    }

    public class RangeMergePolicy : MergePolicy
    {
        internal bool doMerge = false;
        internal int start;
        internal int length;
        private readonly bool useCompoundFile;
        private RangeMergePolicy(bool useCompoundFile)
        {
            this.useCompoundFile = useCompoundFile;
        }

        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindMerges(MergeTrigger mergeTrigger, SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            Org.Apache.Lucene.Index.MergePolicy.MergeSpecification ms = new Org.Apache.Lucene.Index.MergePolicy.MergeSpecification();
            if (doMerge)
            {
                Org.Apache.Lucene.Index.MergePolicy.OneMerge om = new Org.Apache.Lucene.Index.MergePolicy.OneMerge(segmentInfos.AsList().SubList(start, start + length));
                ms.Add(om);
                doMerge = false;
                return ms;
            }

            return null;
        }

        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindForcedMerges(SegmentInfos segmentInfos, int maxSegmentCount, Dictionary<SegmentCommitInfo, bool> segmentsToMerge, MergeContext mergeContext)
        {
            return null;
        }

        public override Org.Apache.Lucene.Index.MergePolicy.MergeSpecification FindForcedDeletesMerges(SegmentInfos segmentInfos, MergeContext mergeContext)
        {
            return null;
        }

        public override bool UseCompoundFile(SegmentInfos segments, SegmentCommitInfo newSegment, MergeContext mergeContext)
        {
            return useCompoundFile;
        }
    }
}