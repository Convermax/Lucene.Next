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
public class TestIndexingSequenceNumbers : LuceneTestCase
{
    public virtual void TestBasic()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        long a = w.AddDocument(new Org.Apache.Lucene.Document.Document());
        long b = w.AddDocument(new Org.Apache.Lucene.Document.Document());
        AssertTrue(b > a);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestAfterRefresh()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        long a = w.AddDocument(new Org.Apache.Lucene.Document.Document());
        DirectoryReader.Open(w).Dispose();
        long b = w.AddDocument(new Org.Apache.Lucene.Document.Document());
        AssertTrue(b > a);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestAfterCommit()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        long a = w.AddDocument(new Org.Apache.Lucene.Document.Document());
        w.Commit();
        long b = w.AddDocument(new Org.Apache.Lucene.Document.Document());
        AssertTrue(b > a);
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStressUpdateSameID()
    {
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
            ThreadWrapper[] threads = new ThreadWrapper[TestUtil.NextInt(Random(), 2, 5)];
            CountDownLatch startingGun = new CountDownLatch(1);
            long[] seqNos = new long[threads.Length];
            Term id = new Term("id", "id");
            // multiple threads update the same document
            for (int i = 0; i < threads.Length; i++)
            {
                int threadID = i;
                threads[i] = new AnonymousThreadWrapper(threadID, startingGun, seqNos, w, id);
                threads[i].Start();
            }

            startingGun.CountDown();
            foreach (ThreadWrapper thread in threads)
            {
                thread.Join();
            }

            // now confirm that the reported sequence numbers agree with the index:
            int maxThread = 0;
            HashSet<long> allSeqNos = new HashSet();
            for (int i = 0; i < threads.Length; i++)
            {
                allSeqNos.Add(seqNos[i]);
                if (seqNos[i] > seqNos[maxThread])
                {
                    maxThread = i;
                }
            }

            // make sure all sequence numbers were different
            AssertEquals(threads.Length, allSeqNos.Count);
            Org.Apache.Lucene.Index.DirectoryReader r = w.GetReader();
            IndexSearcher s = NewSearcher(r);
            TopDocs hits = s.Search(new TermQuery(id), 1);
            AssertEquals("maxDoc: " + r.MaxDoc(), 1, hits.totalHits.Value());
            Org.Apache.Lucene.Document.Document doc = r.StoredFields().Document(hits.scoreDocs[0].doc);
            AssertEquals(maxThread, doc.GetField("thread").NumericValue().IntValue());
            r.Dispose();
            w.Dispose();
            dir.Dispose();
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StoredField("thread", threadID));
                doc.Add(new StringField("id", "id", Field.Store.NO));
                startingGun.Await();
                for (int j = 0; j < 100; j++)
                {
                    if (Random().NextBoolean())
                    {
                        seqNos[threadID] = w.UpdateDocument(id, doc);
                    }
                    else
                    {
                        seqNos[threadID] = w.UpdateDocuments(id, DummyArrays.AsList(doc));
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly int threadID;
        private readonly CountDownLatch startingGun;
        private readonly long[] seqNos;
        private readonly RandomIndexWriter w;
        private readonly Term id;
        public AnonymousThreadWrapper(int threadID, CountDownLatch startingGun, long[] seqNos, RandomIndexWriter w, Term id)
        {
            this.threadID = threadID;
            this.startingGun = startingGun;
            this.seqNos = seqNos;
            this.w = w;
            this.id = id;
        }
    }

    internal class Operation
    {
        // 0 = update, 1 = delete, 2 = commit, 3 = add
        internal byte what;
        internal int id;
        internal int threadID;
        internal long seqNo;
    }

    public virtual void TestStressConcurrentCommit()
    {
        int opCount = AtLeast(10000);
        int idCount = TestUtil.NextInt(Random(), 10, 1000);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexDeletionPolicy(NoDeletionPolicy.INSTANCE);
        // Cannot use RIW since it randomly commits:
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        int numThreads = TestUtil.NextInt(Random(), 2, 10);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        // System.out.println("TEST: iter=" + iter + " opCount=" + opCount + " idCount=" + idCount + "
        // threadCount=" + threads.length);
        CountDownLatch startingGun = new CountDownLatch(1);
        IList<IList<Operation>> threadOps = new List();
        object commitLock = new object ();
        IList<Operation> commits = new List();
        // multiple threads update the same set of documents, and we randomly commit, recording the
        // commit seqNo and then opening each commit in
        // the end to verify it reflects the correct updates
        for (int i = 0; i < threads.Length; i++)
        {
            IList<Operation> ops = new List();
            threadOps.Add(ops);
            int threadID = i;
            threads[i] = new AnonymousThreadWrapper1(startingGun, opCount, threadID, commitLock, w, commits, idCount, ops);
            threads[i].Start();
        }

        startingGun.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        Operation commitOp = new Operation();
        commitOp.seqNo = w.Commit();
        if (commitOp.seqNo != -1)
        {
            commits.Add(commitOp);
        }

        IList<IndexCommit> indexCommits = DirectoryReader.ListCommits(dir);
        AssertEquals(commits.Count, indexCommits.Count);
        int[] expectedThreadIDs = new int[idCount];
        long[] seqNos = new long[idCount];
        // System.out.println("TEST: " + commits.size() + " commits");
        for (int i = 0; i < commits.Count; i++)
        {
            // this commit point should reflect all operations <= this seqNo
            long commitSeqNo = commits[i].seqNo;
            DummyArrays.Fill(expectedThreadIDs, -1);
            DummyArrays.Fill(seqNos, 0);
            for (int threadID = 0; threadID < threadOps.Count; threadID++)
            {
                long lastSeqNo = 0;
                foreach (Operation op in threadOps[threadID])
                {
                    if (op.seqNo <= commitSeqNo && op.seqNo > seqNos[op.id])
                    {
                        seqNos[op.id] = op.seqNo;
                        if (op.what == 0)
                        {
                            expectedThreadIDs[op.id] = threadID;
                        }
                        else
                        {
                            expectedThreadIDs[op.id] = -1;
                        }
                    }

                    AssertTrue(op.seqNo > lastSeqNo);
                    lastSeqNo = op.seqNo;
                }
            }

            Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(indexCommits[i]);
            IndexSearcher s = new IndexSearcher(r);
            for (int id = 0; id < idCount; id++)
            {
                // System.out.println("TEST: check id=" + id + " expectedThreadID=" +
                // expectedThreadIDs[id]);
                TopDocs hits = s.Search(new TermQuery(new Term("id", "" + id)), 1);
                if (expectedThreadIDs[id] != -1)
                {
                    AssertEquals(1, hits.totalHits.Value());
                    Org.Apache.Lucene.Document.Document doc = r.StoredFields().Document(hits.scoreDocs[0].doc);
                    int actualThreadID = doc.GetField("thread").NumericValue().IntValue();
                    if (expectedThreadIDs[id] != actualThreadID)
                    {
                        System.@out.Println("FAIL: id=" + id + " expectedThreadID=" + expectedThreadIDs[id] + " vs actualThreadID=" + actualThreadID + " commitSeqNo=" + commitSeqNo + " numThreads=" + numThreads);
                        for (int threadID = 0; threadID < threadOps.Count; threadID++)
                        {
                            foreach (Operation op in threadOps[threadID])
                            {
                                if (id == op.id)
                                {
                                    System.@out.Println("  threadID=" + threadID + " seqNo=" + op.seqNo + " " + (op.what == 2 ? "updated" : "deleted"));
                                }
                            }
                        }

                        AssertEquals("id=" + id, expectedThreadIDs[id], actualThreadID);
                    }
                }
                else if (hits.totalHits.Value() != 0)
                {
                    System.@out.Println("FAIL: id=" + id + " expectedThreadID=" + expectedThreadIDs[id] + " vs totalHits=" + hits.totalHits.Value() + " commitSeqNo=" + commitSeqNo + " numThreads=" + numThreads);
                    for (int threadID = 0; threadID < threadOps.Count; threadID++)
                    {
                        foreach (Operation op in threadOps[threadID])
                        {
                            if (id == op.id)
                            {
                                System.@out.Println("  threadID=" + threadID + " seqNo=" + op.seqNo + " " + (op.what == 2 ? "updated" : "del"));
                            }
                        }
                    }

                    AssertEquals(0, hits.totalHits.Value());
                }
            }

            w.Dispose();
            r.Dispose();
        }

        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                startingGun.Await();
                for (int i = 0; i < opCount; i++)
                {
                    Operation op = new Operation();
                    op.threadID = threadID;
                    if (Random().NextInt(500) == 17)
                    {
                        op.what = 2;
                        lock (commitLock)
                        {
                            op.seqNo = w.Commit();
                            if (op.seqNo != -1)
                            {
                                commits.Add(op);
                            }
                        }
                    }
                    else
                    {
                        op.id = Random().NextInt(idCount);
                        Term idTerm = new Term("id", "" + op.id);
                        if (Random().NextInt(10) == 1)
                        {
                            op.what = 1;
                            if (Random().NextBoolean())
                            {
                                op.seqNo = w.DeleteDocuments(idTerm);
                            }
                            else
                            {
                                op.seqNo = w.DeleteDocuments(new TermQuery(idTerm));
                            }
                        }
                        else
                        {
                            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                            doc.Add(new StoredField("thread", threadID));
                            doc.Add(new StringField("id", "" + op.id, Field.Store.NO));
                            if (Random().NextBoolean())
                            {
                                IList<Org.Apache.Lucene.Document.Document> docs = new List();
                                docs.Add(doc);
                                op.seqNo = w.UpdateDocuments(idTerm, docs);
                            }
                            else
                            {
                                op.seqNo = w.UpdateDocument(idTerm, doc);
                            }

                            op.what = 0;
                        }

                        ops.Add(op);
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly // System.out.println("TEST: iter=" + iter + " opCount=" + opCount + " idCount=" + idCount + "
        // threadCount=" + threads.length);
        CountDownLatch startingGun;
        private readonly int opCount;
        private readonly int threadID;
        private readonly object commitLock;
        private readonly // Cannot use RIW since it randomly commits:
        Org.Apache.Lucene.Index.IndexWriter w;
        private readonly IList<Operation> commits;
        private readonly int idCount;
        private readonly IList<Operation> ops;
        public AnonymousThreadWrapper1(// System.out.println("TEST: iter=" + iter + " opCount=" + opCount + " idCount=" + idCount + "
        // threadCount=" + threads.length);
        CountDownLatch startingGun, int opCount, int threadID, object commitLock, // Cannot use RIW since it randomly commits:
        Org.Apache.Lucene.Index.IndexWriter w, IList<Operation> commits, int idCount, IList<Operation> ops)
        {
            this.startingGun = startingGun;
            this.opCount = opCount;
            this.threadID = threadID;
            this.commitLock = commitLock;
            this.w = w;
            this.commits = commits;
            this.idCount = idCount;
            this.ops = ops;
        }
    }

    public virtual void TestStressConcurrentDocValuesUpdatesCommit()
    {
        int opCount = AtLeast(10000);
        int idCount = TestUtil.NextInt(Random(), 10, 1000);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexDeletionPolicy(NoDeletionPolicy.INSTANCE);
        // Cannot use RIW since it randomly commits:
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        int numThreads = TestUtil.NextInt(Random(), 2, 10);
        if (VERBOSE)
        {
            System.@out.Println("TEST: numThreads=" + numThreads);
        }

        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        // System.out.println("TEST: iter=" + iter + " opCount=" + opCount + " idCount=" + idCount + "
        // threadCount=" + threads.length);
        CountDownLatch startingGun = new CountDownLatch(1);
        IList<IList<Operation>> threadOps = new List();
        object commitLock = new object ();
        IList<Operation> commits = new List();
        IList<Operation> ops1 = new List();
        threadOps.Add(ops1);
        // pre-index every ID so none are missing:
        for (int id = 0; id < idCount; id++)
        {
            int threadID = 0;
            Operation op = new Operation();
            op.threadID = threadID;
            op.id = id;
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StoredField("thread", threadID));
            doc.Add(new NumericDocValuesField("thread", threadID));
            doc.Add(new StringField("id", "" + id, Field.Store.NO));
            op.seqNo = w.AddDocument(doc);
            ops1.Add(op);
        }

        // multiple threads update the same set of documents, and we randomly commit, recording the
        // commit seqNo and then opening each commit in
        // the end to verify it reflects the correct updates
        for (int i = 0; i < threads.Length; i++)
        {
            IList<Operation> ops;
            if (i == 0)
            {
                ops = threadOps[0];
            }
            else
            {
                ops = new List();
                threadOps.Add(ops);
            }

            int threadID = i;
            threads[i] = new AnonymousThreadWrapper2(startingGun, opCount, threadID, commitLock, w, commits, idCount, ops);
            threads[i].SetName("thread" + i);
            threads[i].Start();
        }

        startingGun.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        Operation commitOp = new Operation();
        commitOp.seqNo = w.Commit();
        if (commitOp.seqNo != -1)
        {
            commits.Add(commitOp);
        }

        IList<IndexCommit> indexCommits = DirectoryReader.ListCommits(dir);
        AssertEquals(commits.Count, indexCommits.Count);
        int[] expectedThreadIDs = new int[idCount];
        long[] seqNos = new long[idCount];
        // System.out.println("TEST: " + commits.size() + " commits");
        for (int i = 0; i < commits.Count; i++)
        {
            // this commit point should reflect all operations <= this seqNo
            long commitSeqNo = commits[i].seqNo;
            DummyArrays.Fill(expectedThreadIDs, -1);
            DummyArrays.Fill(seqNos, 0);
            for (int threadID = 0; threadID < threadOps.Count; threadID++)
            {
                long lastSeqNo = 0;
                foreach (Operation op in threadOps[threadID])
                {
                    if (op.seqNo <= commitSeqNo && op.seqNo > seqNos[op.id])
                    {
                        seqNos[op.id] = op.seqNo;
                        if (!(op.what == 0))
                            Debug.Fail("op.what==0");
                        expectedThreadIDs[op.id] = threadID;
                    }

                    AssertTrue(op.seqNo > lastSeqNo);
                    lastSeqNo = op.seqNo;
                }
            }

            Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(indexCommits[i]);
            IndexSearcher s = new IndexSearcher(r);
            for (int id = 0; id < idCount; id++)
            {
                // System.out.println("TEST: check id=" + id + " expectedThreadID=" +
                // expectedThreadIDs[id]);
                TopDocs hits = s.Search(new TermQuery(new Term("id", "" + id)), 1);
                NumericDocValues docValues = MultiDocValues.GetNumericValues(r, "thread");
                // We pre-add all ids up front:
                if (!(expectedThreadIDs[id] != -1))
                    Debug.Fail("expectedThreadIDs[id]!=-1");
                AssertEquals(1, hits.totalHits.Value());
                int hitDoc = hits.scoreDocs[0].doc;
                AssertEquals(hitDoc, docValues.Advance(hitDoc));
                int actualThreadID = (int)(docValues.LongValue());
                if (expectedThreadIDs[id] != actualThreadID)
                {
                    System.@out.Println("FAIL: commit=" + i + " (of " + commits.Count + ") id=" + id + " expectedThreadID=" + expectedThreadIDs[id] + " vs actualThreadID=" + actualThreadID + " commitSeqNo=" + commitSeqNo + " numThreads=" + numThreads + " reader=" + r + " commit=" + indexCommits[i]);
                    for (int threadID = 0; threadID < threadOps.Count; threadID++)
                    {
                        foreach (Operation op in threadOps[threadID])
                        {
                            if (id == op.id)
                            {
                                System.@out.Println("  threadID=" + threadID + " seqNo=" + op.seqNo);
                            }
                        }
                    }

                    AssertEquals("id=" + id + " docID=" + hits.scoreDocs[0].doc, expectedThreadIDs[id], actualThreadID);
                }
            }

            w.Dispose();
            r.Dispose();
        }

        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper2 : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                startingGun.Await();
                for (int i = 0; i < opCount; i++)
                {
                    Operation op = new Operation();
                    op.threadID = threadID;
                    if (Random().NextInt(500) == 17)
                    {
                        op.what = 2;
                        lock (commitLock)
                        {
                            op.seqNo = w.Commit();
                            if (op.seqNo != -1)
                            {
                                commits.Add(op);
                            }
                        }
                    }
                    else
                    {
                        op.id = Random().NextInt(idCount);
                        Term idTerm = new Term("id", "" + op.id);
                        op.seqNo = w.UpdateNumericDocValue(idTerm, "thread", threadID);
                        op.what = 0;
                        ops.Add(op);
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly // System.out.println("TEST: iter=" + iter + " opCount=" + opCount + " idCount=" + idCount + "
        // threadCount=" + threads.length);
        CountDownLatch startingGun;
        private readonly int opCount;
        private readonly int threadID;
        private readonly object commitLock;
        private readonly // Cannot use RIW since it randomly commits:
        Org.Apache.Lucene.Index.IndexWriter w;
        private readonly IList<Operation> commits;
        private readonly int idCount;
        private readonly IList<Operation> ops;
        public AnonymousThreadWrapper2(// System.out.println("TEST: iter=" + iter + " opCount=" + opCount + " idCount=" + idCount + "
        // threadCount=" + threads.length);
        CountDownLatch startingGun, int opCount, int threadID, object commitLock, // Cannot use RIW since it randomly commits:
        Org.Apache.Lucene.Index.IndexWriter w, IList<Operation> commits, int idCount, IList<Operation> ops)
        {
            this.startingGun = startingGun;
            this.opCount = opCount;
            this.threadID = threadID;
            this.commitLock = commitLock;
            this.w = w;
            this.commits = commits;
            this.idCount = idCount;
            this.ops = ops;
        }
    }

    public virtual void TestStressConcurrentAddAndDeleteAndCommit()
    {
        int opCount = AtLeast(10000);
        int idCount = TestUtil.NextInt(Random(), 10, 1000);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetIndexDeletionPolicy(NoDeletionPolicy.INSTANCE);
        // Cannot use RIW since it randomly commits:
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        int numThreads = TestUtil.NextInt(Random(), 2, 5);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        // System.out.println("TEST: iter=" + iter + " opCount=" + opCount + " idCount=" + idCount + "
        // threadCount=" + threads.length);
        CountDownLatch startingGun = new CountDownLatch(1);
        IList<IList<Operation>> threadOps = new List();
        object commitLock = new object ();
        IList<Operation> commits = new List();
        // multiple threads update the same set of documents, and we randomly commit
        for (int i = 0; i < threads.Length; i++)
        {
            IList<Operation> ops = new List();
            threadOps.Add(ops);
            int threadID = i;
            threads[i] = new AnonymousThreadWrapper3(startingGun, opCount, threadID, commitLock, w, commits, idCount, ops);
            threads[i].SetName("thread" + threadID);
            threads[i].Start();
        }

        startingGun.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }

        Operation commitOp = new Operation();
        commitOp.seqNo = w.Commit();
        if (commitOp.seqNo != -1)
        {
            commits.Add(commitOp);
        }

        IList<IndexCommit> indexCommits = DirectoryReader.ListCommits(dir);
        AssertEquals(commits.Count, indexCommits.Count);
        // how many docs with this id are expected:
        int[] expectedCounts = new int[idCount];
        long[] lastDelSeqNos = new long[idCount];
        // System.out.println("TEST: " + commits.size() + " commits");
        for (int i = 0; i < commits.Count; i++)
        {
            // this commit point should reflect all operations <= this seqNo
            long commitSeqNo = commits[i].seqNo;
            // System.out.println("  commit " + i + ": seqNo=" + commitSeqNo + " segs=" +
            // indexCommits.get(i));
            // first find the highest seqNo of the last delete op, for each id, prior to this commit:
            DummyArrays.Fill(lastDelSeqNos, -1);
            for (int threadID = 0; threadID < threadOps.Count; threadID++)
            {
                long lastSeqNo = 0;
                foreach (Operation op in threadOps[threadID])
                {
                    if (op.what == 1 && op.seqNo <= commitSeqNo && op.seqNo > lastDelSeqNos[op.id])
                    {
                        lastDelSeqNos[op.id] = op.seqNo;
                    }

                    // within one thread the seqNos must only increase:
                    AssertTrue(op.seqNo > lastSeqNo);
                    lastSeqNo = op.seqNo;
                }
            }

            // then count how many adds happened since the last delete and before this commit:
            DummyArrays.Fill(expectedCounts, 0);
            for (int threadID = 0; threadID < threadOps.Count; threadID++)
            {
                foreach (Operation op in threadOps[threadID])
                {
                    if (op.what == 3 && op.seqNo <= commitSeqNo && op.seqNo > lastDelSeqNos[op.id])
                    {
                        expectedCounts[op.id]++;
                    }
                }
            }

            Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(indexCommits[i]);
            IndexSearcher s = new IndexSearcher(r);
            for (int id = 0; id < idCount; id++)
            {
                // System.out.println("TEST: check id=" + id + " expectedThreadID=" +
                // expectedThreadIDs[id]);
                int actualCount = s.Count(new TermQuery(new Term("id", "" + id)));
                if (expectedCounts[id] != actualCount)
                {
                    System.@out.Println("TEST: FAIL r=" + r + " id=" + id + " commitSeqNo=" + commitSeqNo);
                    for (int threadID = 0; threadID < threadOps.Count; threadID++)
                    {
                        int opCount2 = 0;
                        foreach (Operation op in threadOps[threadID])
                        {
                            if (op.id == id)
                            {
                                bool shouldCount = op.seqNo <= commitSeqNo && op.seqNo > lastDelSeqNos[op.id];
                                System.@out.Println("  id=" + id + " what=" + op.what + " threadop=" + threadID + "-" + opCount2 + " seqNo=" + op.seqNo + " vs lastDelSeqNo=" + lastDelSeqNos[op.id] + " shouldCount=" + shouldCount);
                            }

                            opCount2++;
                        }
                    }

                    TopDocs hits = s.Search(new TermQuery(new Term("id", "" + id)), 1 + actualCount);
                    StoredFields storedFields = s.StoredFields();
                    foreach (ScoreDoc hit in hits.scoreDocs)
                    {
                        System.@out.Println("  hit: " + storedFields.Document(hit.doc)["threadop"]);
                    }

                    foreach (LeafReaderContext ctx in r.Leaves())
                    {
                        System.@out.Println("  sub=" + ctx.Reader());
                        Bits liveDocs = ctx.Reader().GetLiveDocs();
                        storedFields = ctx.Reader().StoredFields();
                        for (int docID = 0; docID < ctx.Reader().MaxDoc(); docID++)
                        {
                            System.@out.Println("    docID=" + docID + " threadop=" + storedFields.Document(docID)["threadop"] + (liveDocs != null && liveDocs[docID] == false ? " (deleted)" : ""));
                        }
                    }

                    AssertEquals("commit " + i + " of " + commits.Count + " id=" + id + " reader=" + r, expectedCounts[id], actualCount);
                }
            }

            w.Dispose();
            r.Dispose();
        }

        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper3 : ThreadWrapper
    {
        public void Run()
        {
            try
            {
                startingGun.Await();
                for (int i = 0; i < opCount; i++)
                {
                    Operation op = new Operation();
                    op.threadID = threadID;
                    if (Random().NextInt(500) == 17)
                    {
                        op.what = 2;
                        lock (commitLock)
                        {
                            op.seqNo = w.Commit();
                            if (op.seqNo != -1)
                            {
                                commits.Add(op);
                            }
                        }
                    }
                    else
                    {
                        op.id = Random().NextInt(idCount);
                        Term idTerm = new Term("id", "" + op.id);
                        if (Random().NextInt(10) == 1)
                        {
                            op.what = 1;
                            if (Random().NextBoolean())
                            {
                                op.seqNo = w.DeleteDocuments(idTerm);
                            }
                            else
                            {
                                op.seqNo = w.DeleteDocuments(new TermQuery(idTerm));
                            }
                        }
                        else
                        {
                            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                            doc.Add(new StoredField("threadop", threadID + "-" + ops.Count));
                            doc.Add(new StringField("id", "" + op.id, Field.Store.NO));
                            if (Random().NextBoolean())
                            {
                                IList<Org.Apache.Lucene.Document.Document> docs = new List();
                                docs.Add(doc);
                                op.seqNo = w.AddDocuments(docs);
                            }
                            else
                            {
                                op.seqNo = w.AddDocument(doc);
                            }

                            op.what = 3;
                        }

                        ops.Add(op);
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }

        private readonly // System.out.println("TEST: iter=" + iter + " opCount=" + opCount + " idCount=" + idCount + "
        // threadCount=" + threads.length);
        CountDownLatch startingGun;
        private readonly int opCount;
        private readonly int threadID;
        private readonly object commitLock;
        private readonly // Cannot use RIW since it randomly commits:
        Org.Apache.Lucene.Index.IndexWriter w;
        private readonly IList<Operation> commits;
        private readonly int idCount;
        private readonly IList<Operation> ops;
        public AnonymousThreadWrapper3(// System.out.println("TEST: iter=" + iter + " opCount=" + opCount + " idCount=" + idCount + "
        // threadCount=" + threads.length);
        CountDownLatch startingGun, int opCount, int threadID, object commitLock, // Cannot use RIW since it randomly commits:
        Org.Apache.Lucene.Index.IndexWriter w, IList<Operation> commits, int idCount, IList<Operation> ops)
        {
            this.startingGun = startingGun;
            this.opCount = opCount;
            this.threadID = threadID;
            this.commitLock = commitLock;
            this.w = w;
            this.commits = commits;
            this.idCount = idCount;
            this.ops = ops;
        }
    }

    public virtual void TestDeleteAll()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        long a = w.AddDocument(new Org.Apache.Lucene.Document.Document());
        long b = w.DeleteAll();
        AssertTrue(a < b);
        long c = w.Commit();
        AssertTrue(b < c);
        w.Dispose();
        dir.Dispose();
    }
}