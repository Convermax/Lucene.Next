using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestStressIndexing2 : LuceneTestCase
{
    internal static int maxFields = 4;
    internal static int bigFieldSize = 10;
    internal static bool sameFieldOrder = false;
    internal static int mergeFactor = 3;
    internal static int maxBufferedDocs = 3;
    internal static int seed = 0;
    private static Dictionary<string, FieldType> fieldTypes;
    public override void SetUp()
    {
        base.SetUp();
        fieldTypes = new ConcurrentDictionary();
    }

    public virtual void TestRandomIWReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewMaybeVirusCheckingDirectory();
        // TODO: verify equals using IW.getReader
        DocsAndWriter dw = IndexRandomIWReader(5, 3, 100, dir);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dw.writer);
        dw.writer.Commit();
        VerifyEquals(Random(), reader, dir, "id");
        reader.Dispose();
        dw.writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandom()
    {
        Org.Apache.Lucene.Store.Directory dir1 = NewMaybeVirusCheckingDirectory();
        Org.Apache.Lucene.Store.Directory dir2 = NewMaybeVirusCheckingDirectory();
        // mergeFactor=2; maxBufferedDocs=2; Map docs = indexRandom(1, 3, 2, dir1);
        bool doReaderPooling = Random().NextBoolean();
        Dictionary<string, Org.Apache.Lucene.Document.Document> docs = IndexRandom(5, 3, 100, dir1, doReaderPooling);
        IndexSerial(Random(), docs, dir2);
        VerifyEquals(dir1, dir2, "id");
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestMultiConfig()
    {
        int num = AtLeast(3);
        for (int i = 0; i < num; i++)
        {
            // increase iterations for better testing
            if (VERBOSE)
            {
                System.@out.Println("\n\nTEST: top iter=" + i);
            }

            sameFieldOrder = Random().NextBoolean();
            mergeFactor = Random().NextInt(3) + 2;
            maxBufferedDocs = Random().NextInt(3) + 2;
            bool doReaderPooling = Random().NextBoolean();
            seed++;
            int nThreads = Random().NextInt(5) + 1;
            int iter = Random().NextInt(5) + 1;
            int range = Random().NextInt(20) + 1;
            Org.Apache.Lucene.Store.Directory dir1 = NewDirectory();
            Org.Apache.Lucene.Store.Directory dir2 = NewDirectory();
            if (VERBOSE)
            {
                System.@out.Println("  nThreads=" + nThreads + " iter=" + iter + " range=" + range + " doPooling=" + doReaderPooling + " sameFieldOrder=" + sameFieldOrder + " mergeFactor=" + mergeFactor + " maxBufferedDocs=" + maxBufferedDocs);
            }

            Dictionary<string, Org.Apache.Lucene.Document.Document> docs = IndexRandom(nThreads, iter, range, dir1, doReaderPooling);
            if (VERBOSE)
            {
                System.@out.Println("TEST: index serial");
            }

            IndexSerial(Random(), docs, dir2);
            if (VERBOSE)
            {
                System.@out.Println("TEST: verify");
            }

            VerifyEquals(dir1, dir2, "id");
            dir1.Dispose();
            dir2.Dispose();
        }
    }

    internal IndexingThread[] threads;
    internal static IComparer<IndexableField> fieldNameComparator = new AnonymousIComparer();
    private sealed class AnonymousIComparer : IComparer<IndexableField>
    {
        public int Compare(IndexableField o1, IndexableField o2)
        {
            return o1.Name().CompareTo(o2.Name());
        }
    }

    public class DocsAndWriter
    {
        internal Dictionary<string, Org.Apache.Lucene.Document.Document> docs;
        internal Org.Apache.Lucene.Index.IndexWriter writer;
    }

    public virtual DocsAndWriter IndexRandomIWReader(int nThreads, int iterations, int range, Org.Apache.Lucene.Store.Directory dir)
    {
        Dictionary<string, Org.Apache.Lucene.Document.Document> docs = new Dictionary();
        Org.Apache.Lucene.Index.IndexWriter w = RandomIndexWriter.MockIndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetRAMBufferSizeMB(0.1).SetMaxBufferedDocs(maxBufferedDocs).SetMergePolicy(NewLogMergePolicy()), Random());
        w.Commit();
        LogMergePolicy lmp = (LogMergePolicy)(w.GetConfig().GetMergePolicy());
        lmp.SetNoCFSRatio(0.0);
        lmp.SetMergeFactor(mergeFactor);
        threads = new IndexingThread[nThreads];
        for (int i = 0; i < threads.Length; i++)
        {
            IndexingThread th = new IndexingThread();
            th.w = w;
            th.@base = 1000000 * i;
            th.range = range;
            th.iterations = iterations;
            threads[i] = th;
        }

        for (int i = 0; i < threads.Length; i++)
        {
            threads[i].Start();
        }

        for (int i = 0; i < threads.Length; i++)
        {
            threads[i].Join();
        }

        for (int i = 0; i < threads.Length; i++)
        {
            IndexingThread th = threads[i];
            lock (th)
            {
                docs.PutAll(th.docs);
            }
        }

        TestUtil.CheckIndex(dir);
        DocsAndWriter dw = new DocsAndWriter();
        dw.docs = docs;
        dw.writer = w;
        return dw;
    }

    public virtual Dictionary<string, Org.Apache.Lucene.Document.Document> IndexRandom(int nThreads, int iterations, int range, Org.Apache.Lucene.Store.Directory dir, bool doReaderPooling)
    {
        Dictionary<string, Org.Apache.Lucene.Document.Document> docs = new Dictionary();
        Org.Apache.Lucene.Index.IndexWriter w = RandomIndexWriter.MockIndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetRAMBufferSizeMB(0.1).SetMaxBufferedDocs(maxBufferedDocs).SetReaderPooling(doReaderPooling).SetMergePolicy(NewLogMergePolicy()), Random());
        LogMergePolicy lmp = (LogMergePolicy)(w.GetConfig().GetMergePolicy());
        lmp.SetNoCFSRatio(0.0);
        lmp.SetMergeFactor(mergeFactor);
        threads = new IndexingThread[nThreads];
        for (int i = 0; i < threads.Length; i++)
        {
            IndexingThread th = new IndexingThread();
            th.w = w;
            th.@base = 1000000 * i;
            th.range = range;
            th.iterations = iterations;
            threads[i] = th;
        }

        for (int i = 0; i < threads.Length; i++)
        {
            threads[i].Start();
        }

        for (int i = 0; i < threads.Length; i++)
        {
            threads[i].Join();
        }

        // w.forceMerge(1);
        w.Dispose();
        for (int i = 0; i < threads.Length; i++)
        {
            IndexingThread th = threads[i];
            lock (th)
            {
                docs.PutAll(th.docs);
            }
        }

        // System.out.println("TEST: checkindex");
        TestUtil.CheckIndex(dir);
        return docs;
    }

    public static void IndexSerial(Random random, Dictionary<string, Org.Apache.Lucene.Document.Document> docs, Org.Apache.Lucene.Store.Directory dir)
    {
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, LuceneTestCase.NewIndexWriterConfig(random, new MockAnalyzer(random)).SetMergePolicy(NewLogMergePolicy()));
        // index all docs in a single thread
        IEnumerator<Org.Apache.Lucene.Document.Document> iter = docs.Values().GetEnumerator();
        while (iter.HasNext())
        {
            Org.Apache.Lucene.Document.Document d = iter.Next();
            List<IndexableField> fields = new List();
            fields.AddAll(d.GetFields());
            // put fields in same order each time
            Collections.Sort(fields, fieldNameComparator);
            Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
            for (int i = 0; i < fields.Count; i++)
            {
                d1.Add(fields[i]);
            }

            w.AddDocument(d1); // System.out.println("indexing "+d1);
        }

        w.Dispose();
    }

    public virtual void VerifyEquals(Random r, Org.Apache.Lucene.Index.DirectoryReader r1, Org.Apache.Lucene.Store.Directory dir2, string idField)
    {
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.Open(dir2);
        VerifyEquals(r1, r2, idField);
        r2.Dispose();
    }

    public virtual void VerifyEquals(Org.Apache.Lucene.Store.Directory dir1, Org.Apache.Lucene.Store.Directory dir2, string idField)
    {
        Org.Apache.Lucene.Index.DirectoryReader r1 = DirectoryReader.Open(dir1);
        Org.Apache.Lucene.Index.DirectoryReader r2 = DirectoryReader.Open(dir2);
        VerifyEquals(r1, r2, idField);
        r1.Dispose();
        r2.Dispose();
    }

    private static void PrintDocs(Org.Apache.Lucene.Index.DirectoryReader r)
    {
        foreach (LeafReaderContext ctx in r.Leaves())
        {
            // TODO: improve this
            LeafReader sub = ctx.Reader();
            Bits liveDocs = sub.GetLiveDocs();
            StoredFields storedFields = sub.StoredFields();
            System.@out.Println("  " + ((SegmentReader)(sub)).GetSegmentInfo());
            for (int docID = 0; docID < sub.MaxDoc(); docID++)
            {
                Org.Apache.Lucene.Document.Document doc = storedFields.Document(docID);
                if (liveDocs == null || liveDocs[docID])
                {
                    System.@out.Println("    docID=" + docID + " id:" + doc["id"]);
                }
                else
                {
                    System.@out.Println("    DEL docID=" + docID + " id:" + doc["id"]);
                }
            }
        }
    }

    private static int NextNonDeletedDoc(PostingsEnum it, Bits liveDocs)
    {
        int doc = it.NextDoc();
        while (doc != DocIdSetIterator.NO_MORE_DOCS && liveDocs != null && liveDocs[doc] == false)
        {
            doc = it.NextDoc();
        }

        return doc;
    }

    public virtual void VerifyEquals(Org.Apache.Lucene.Index.DirectoryReader r1, Org.Apache.Lucene.Index.DirectoryReader r2, string idField)
    {
        if (VERBOSE)
        {
            System.@out.Println("\nr1 docs:");
            PrintDocs(r1);
            System.@out.Println("\nr2 docs:");
            PrintDocs(r2);
        }

        if (r1.NumDocs() != r2.NumDocs())
        {
            if (!(false))
                Debug.Fail("r1.numDocs()=" + r1.NumDocs() + " vs r2.numDocs()=" + r2.NumDocs());
        }

        bool hasDeletes = !(r1.MaxDoc() == r2.MaxDoc() && r1.NumDocs() == r1.MaxDoc());
        // r2 id to r1 id mapping
        int[] r2r1 = new int[r2.MaxDoc()];
        // create mapping from id2 space to id2 based on idField
        if (FieldInfos.GetIndexedFields(r1).IsEmpty())
        {
            AssertTrue(FieldInfos.GetIndexedFields(r2).IsEmpty());
            return;
        }

        Terms terms1 = MultiTerms.GetTerms(r1, idField);
        if (terms1 == null)
        {
            AssertTrue(MultiTerms.GetTerms(r2, idField) == null);
            return;
        }

        Org.Apache.Lucene.Index.TermsEnum termsEnum = terms1.GetEnumerator();
        Bits liveDocs1 = MultiBits.GetLiveDocs(r1);
        Bits liveDocs2 = MultiBits.GetLiveDocs(r2);
        Terms terms2 = MultiTerms.GetTerms(r2, idField);
        if (terms2 == null)
        {
            // make sure r1 is in fact empty (eg has only all
            // deleted docs):
            Bits liveDocs = MultiBits.GetLiveDocs(r1);
            PostingsEnum docs = null;
            while (termsEnum.Next() != null)
            {
                docs = TestUtil.Docs(Random(), termsEnum, docs, PostingsEnum.NONE);
                while (NextNonDeletedDoc(docs, liveDocs) != DocIdSetIterator.NO_MORE_DOCS)
                {
                    Fail("r1 is not empty but r2 is");
                }
            }

            return;
        }

        Org.Apache.Lucene.Index.TermsEnum termsEnum2 = terms2.GetEnumerator();
        PostingsEnum termDocs1 = null;
        PostingsEnum termDocs2 = null;
        while (true)
        {
            BytesRef term = termsEnum.Next();
            // System.out.println("TEST: match id term=" + term);
            if (term == null)
            {
                break;
            }

            termDocs1 = TestUtil.Docs(Random(), termsEnum, termDocs1, PostingsEnum.NONE);
            if (termsEnum2.SeekExact(term))
            {
                termDocs2 = TestUtil.Docs(Random(), termsEnum2, termDocs2, PostingsEnum.NONE);
            }
            else
            {
                termDocs2 = null;
            }

            if (NextNonDeletedDoc(termDocs1, liveDocs1) == DocIdSetIterator.NO_MORE_DOCS)
            {
                // This doc is deleted and wasn't replaced
                AssertTrue(termDocs2 == null || NextNonDeletedDoc(termDocs2, liveDocs2) == DocIdSetIterator.NO_MORE_DOCS);
                continue;
            }

            int id1 = termDocs1.DocID();
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, NextNonDeletedDoc(termDocs1, liveDocs1));
            AssertTrue(NextNonDeletedDoc(termDocs2, liveDocs2) != DocIdSetIterator.NO_MORE_DOCS);
            int id2 = termDocs2.DocID();
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, NextNonDeletedDoc(termDocs2, liveDocs2));
            r2r1[id2] = id1;
            // verify stored fields are equivalent
            try
            {
                VerifyEquals(r1.StoredFields().Document(id1), r2.StoredFields().Document(id2));
            }
            catch (Exception t)
            {
                System.@out.Println("FAILED id=" + term + " id1=" + id1 + " id2=" + id2 + " term=" + term);
                System.@out.Println("  d1=" + r1.StoredFields().Document(id1));
                System.@out.Println("  d2=" + r2.StoredFields().Document(id2));
                throw t;
            }

            try
            {
                // verify term vectors are equivalent
                VerifyEquals(r1.TermVectors()[id1], r2.TermVectors()[id2]);
            }
            catch (Exception e)
            {
                System.@out.Println("FAILED id=" + term + " id1=" + id1 + " id2=" + id2);
                Fields tv1 = r1.TermVectors()[id1];
                System.@out.Println("  d1=" + tv1);
                if (tv1 != null)
                {
                    PostingsEnum dpEnum = null;
                    PostingsEnum dEnum = null;
                    foreach (string field in tv1)
                    {
                        System.@out.Println("    " + field + ":");
                        Terms terms3 = tv1.Terms(field);
                        AssertNotNull(terms3);
                        Org.Apache.Lucene.Index.TermsEnum termsEnum3 = terms3.GetEnumerator();
                        BytesRef term2;
                        while ((term2 = termsEnum3.Next()) != null)
                        {
                            System.@out.Println("      " + term2.Utf8ToString() + ": freq=" + termsEnum3.TotalTermFreq());
                            dpEnum = termsEnum3.Postings(dpEnum, PostingsEnum.ALL);
                            if (terms3.HasPositions())
                            {
                                AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
                                int freq = dpEnum.Freq();
                                System.@out.Println("        doc=" + dpEnum.DocID() + " freq=" + freq);
                                for (int posUpto = 0; posUpto < freq; posUpto++)
                                {
                                    System.@out.Println("          pos=" + dpEnum.NextPosition());
                                }
                            }
                            else
                            {
                                dEnum = TestUtil.Docs(Random(), termsEnum3, dEnum, PostingsEnum.FREQS);
                                AssertNotNull(dEnum);
                                AssertTrue(dEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
                                int freq = dEnum.Freq();
                                System.@out.Println("        doc=" + dEnum.DocID() + " freq=" + freq);
                            }
                        }
                    }
                }

                Fields tv2 = r2.TermVectors()[id2];
                System.@out.Println("  d2=" + tv2);
                if (tv2 != null)
                {
                    PostingsEnum dpEnum = null;
                    PostingsEnum dEnum = null;
                    foreach (string field in tv2)
                    {
                        System.@out.Println("    " + field + ":");
                        Terms terms3 = tv2.Terms(field);
                        AssertNotNull(terms3);
                        Org.Apache.Lucene.Index.TermsEnum termsEnum3 = terms3.GetEnumerator();
                        BytesRef term2;
                        while ((term2 = termsEnum3.Next()) != null)
                        {
                            System.@out.Println("      " + term2.Utf8ToString() + ": freq=" + termsEnum3.TotalTermFreq());
                            dpEnum = termsEnum3.Postings(dpEnum, PostingsEnum.ALL);
                            if (dpEnum != null)
                            {
                                AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
                                int freq = dpEnum.Freq();
                                System.@out.Println("        doc=" + dpEnum.DocID() + " freq=" + freq);
                                for (int posUpto = 0; posUpto < freq; posUpto++)
                                {
                                    System.@out.Println("          pos=" + dpEnum.NextPosition());
                                }
                            }
                            else
                            {
                                dEnum = TestUtil.Docs(Random(), termsEnum3, dEnum, PostingsEnum.FREQS);
                                AssertNotNull(dEnum);
                                AssertTrue(dEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
                                int freq = dEnum.Freq();
                                System.@out.Println("        doc=" + dEnum.DocID() + " freq=" + freq);
                            }
                        }
                    }
                }

                throw e;
            }
        }

        // System.out.println("TEST: done match id");
        // Verify postings
        // System.out.println("TEST: create te1");
        IEnumerator<string> fields1Enum = FieldInfos.GetIndexedFields(r1).Stream().Sorted().GetEnumerator();
        IEnumerator<string> fields2Enum = FieldInfos.GetIndexedFields(r2).Stream().Sorted().GetEnumerator();
        string field1 = null, field2 = null;
        Org.Apache.Lucene.Index.TermsEnum termsEnum1 = null;
        termsEnum2 = null;
        PostingsEnum docs1 = null, docs2 = null;
        // pack both doc and freq into single element for easy sorting
        long[] info1 = new long[r1.NumDocs()];
        long[] info2 = new long[r2.NumDocs()];
        for (;;)
        {
            BytesRef term1 = null, term2 = null;
            // iterate until we get some docs
            int len1;
            for (;;)
            {
                len1 = 0;
                if (termsEnum1 == null)
                {
                    if (!fields1Enum.HasNext())
                    {
                        break;
                    }

                    field1 = fields1Enum.Next();
                    Terms terms = MultiTerms.GetTerms(r1, field1);
                    if (terms == null)
                    {
                        continue;
                    }

                    termsEnum1 = terms.GetEnumerator();
                }

                term1 = termsEnum1.Next();
                if (term1 == null)
                {
                    // no more terms in this field
                    termsEnum1 = null;
                    continue;
                }

                // System.out.println("TEST: term1=" + term1);
                docs1 = TestUtil.Docs(Random(), termsEnum1, docs1, PostingsEnum.FREQS);
                while (docs1.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    int d = docs1.DocID();
                    if (liveDocs1 != null && liveDocs1[d] == false)
                    {
                        continue;
                    }

                    int f = docs1.Freq();
                    info1[len1] = (((long)(d)) << 32) | f;
                    len1++;
                }

                if (len1 > 0)
                    break;
            }

            // iterate until we get some docs
            int len2;
            for (;;)
            {
                len2 = 0;
                if (termsEnum2 == null)
                {
                    if (!fields2Enum.HasNext())
                    {
                        break;
                    }

                    field2 = fields2Enum.Next();
                    Terms terms = MultiTerms.GetTerms(r2, field2);
                    if (terms == null)
                    {
                        continue;
                    }

                    termsEnum2 = terms.GetEnumerator();
                }

                term2 = termsEnum2.Next();
                if (term2 == null)
                {
                    // no more terms in this field
                    termsEnum2 = null;
                    continue;
                }

                // System.out.println("TEST: term1=" + term1);
                docs2 = TestUtil.Docs(Random(), termsEnum2, docs2, PostingsEnum.FREQS);
                while (docs2.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    if (liveDocs2 != null && liveDocs2[docs2.DocID()] == false)
                    {
                        continue;
                    }

                    int d = r2r1[docs2.DocID()];
                    int f = docs2.Freq();
                    info2[len2] = (((long)(d)) << 32) | f;
                    len2++;
                }

                if (len2 > 0)
                    break;
            }

            AssertEquals(len1, len2);
            // no more terms
            if (len1 == 0)
                break;
            AssertEquals(field1, field2);
            AssertEquals(term1, term2);
            if (!hasDeletes)
                AssertEquals(termsEnum1.DocFreq(), termsEnum2.DocFreq());
            AssertEquals("len1=" + len1 + " len2=" + len2 + " deletes?=" + hasDeletes, term1, term2);
            // sort info2 to get it into ascending docid
            DummyArrays.Sort(info2, 0, len2);
            // now compare
            for (int i = 0; i < len1; i++)
            {
                AssertEquals("i=" + i + " len=" + len1 + " d1=" + (info1[i] >>> 32) + " f1=" + (info1[i] & int.MaxValue) + " d2=" + (info2[i] >>> 32) + " f2=" + (info2[i] & int.MaxValue) + " field=" + field1 + " term=" + term1.Utf8ToString(), info1[i], info2[i]);
            }
        }
    }

    public static void VerifyEquals(Org.Apache.Lucene.Document.Document d1, Org.Apache.Lucene.Document.Document d2)
    {
        IList<IndexableField> ff1 = new List(d1.GetFields());
        IList<IndexableField> ff2 = new List(d2.GetFields());
        Collections.Sort(ff1, fieldNameComparator);
        Collections.Sort(ff2, fieldNameComparator);
        AssertEquals(ff1 + " : " + ff2, ff1.Count, ff2.Count);
        for (int i = 0; i < ff1.Count; i++)
        {
            IndexableField f1 = ff1[i];
            IndexableField f2 = ff2[i];
            if (f1.BinaryValue() != null)
            {
                if (!((f2.BinaryValue() != null)))
                    Debug.Fail("(f2.BinaryValue()!=null)");
            }
            else
            {
                string s1 = f1.StringValue();
                string s2 = f2.StringValue();
                AssertEquals(ff1 + " : " + ff2, s1, s2);
            }
        }
    }

    public static void VerifyEquals(Fields d1, Fields d2)
    {
        if (d1 == null)
        {
            AssertTrue(d2 == null || d2.Count() == 0);
            return;
        }

        AssertTrue(d2 != null);
        IEnumerator<string> fieldsEnum2 = d2.GetEnumerator();
        foreach (string field1 in d1)
        {
            string field2 = fieldsEnum2.Next();
            AssertEquals(field1, field2);
            Terms terms1 = d1.Terms(field1);
            AssertNotNull(terms1);
            Org.Apache.Lucene.Index.TermsEnum termsEnum1 = terms1.GetEnumerator();
            Terms terms2 = d2.Terms(field2);
            AssertNotNull(terms2);
            Org.Apache.Lucene.Index.TermsEnum termsEnum2 = terms2.GetEnumerator();
            PostingsEnum dpEnum1 = null;
            PostingsEnum dpEnum2 = null;
            PostingsEnum dEnum1 = null;
            PostingsEnum dEnum2 = null;
            BytesRef term1;
            while ((term1 = termsEnum1.Next()) != null)
            {
                BytesRef term2 = termsEnum2.Next();
                AssertEquals(term1, term2);
                AssertEquals(termsEnum1.TotalTermFreq(), termsEnum2.TotalTermFreq());
                dpEnum1 = termsEnum1.Postings(dpEnum1, PostingsEnum.ALL);
                dpEnum2 = termsEnum2.Postings(dpEnum2, PostingsEnum.ALL);
                if (terms1.HasPositions())
                {
                    AssertTrue(terms2.HasPositions());
                    int docID1 = dpEnum1.NextDoc();
                    dpEnum2.NextDoc();
                    // docIDs are not supposed to be equal
                    // int docID2 = dpEnum2.nextDoc();
                    // assertEquals(docID1, docID2);
                    AssertTrue(docID1 != DocIdSetIterator.NO_MORE_DOCS);
                    int freq1 = dpEnum1.Freq();
                    int freq2 = dpEnum2.Freq();
                    AssertEquals(freq1, freq2);
                    for (int posUpto = 0; posUpto < freq1; posUpto++)
                    {
                        int pos1 = dpEnum1.NextPosition();
                        int pos2 = dpEnum2.NextPosition();
                        AssertEquals(pos1, pos2);
                        if (terms1.HasOffsets())
                        {
                            AssertTrue(terms2.HasOffsets());
                            AssertEquals(dpEnum1.StartOffset(), dpEnum2.StartOffset());
                            AssertEquals(dpEnum1.EndOffset(), dpEnum2.EndOffset());
                        }
                    }

                    AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dpEnum1.NextDoc());
                    AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dpEnum2.NextDoc());
                }
                else
                {
                    dEnum1 = TestUtil.Docs(Random(), termsEnum1, dEnum1, PostingsEnum.FREQS);
                    dEnum2 = TestUtil.Docs(Random(), termsEnum2, dEnum2, PostingsEnum.FREQS);
                    AssertNotNull(dEnum1);
                    AssertNotNull(dEnum2);
                    int docID1 = dEnum1.NextDoc();
                    dEnum2.NextDoc();
                    // docIDs are not supposed to be equal
                    // int docID2 = dEnum2.nextDoc();
                    // assertEquals(docID1, docID2);
                    AssertTrue(docID1 != DocIdSetIterator.NO_MORE_DOCS);
                    int freq1 = dEnum1.Freq();
                    int freq2 = dEnum2.Freq();
                    AssertEquals(freq1, freq2);
                    AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dEnum1.NextDoc());
                    AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dEnum2.NextDoc());
                }
            }

            AssertNull(termsEnum2.Next());
        }

        AssertFalse(fieldsEnum2.HasNext());
    }

    private class IndexingThread : ThreadWrapper
    {
        internal Org.Apache.Lucene.Index.IndexWriter w;
        internal int @base;
        internal int range;
        internal int iterations;
        internal Dictionary<string, Org.Apache.Lucene.Document.Document> docs = new Dictionary();
        internal Random r;
        public virtual int NextInt(int lim)
        {
            return r.NextInt(lim);
        }

        // start is inclusive and end is exclusive
        public virtual int NextInt(int start, int end)
        {
            return start + r.NextInt(end - start);
        }

        internal char[] buffer = new char[100];
        private int AddUTF8Token(int start)
        {
            int end = start + NextInt(20);
            if (buffer.Length < 1 + end)
            {
                char[] newBuffer = new char[(int)(((1 + end) * 1.25))];
                Array.Copy(buffer, 0, newBuffer, 0, buffer.Length);
                buffer = newBuffer;
            }

            for (int i = start; i < end; i++)
            {
                int t = NextInt(5);
                if (0 == t && i < end - 1)
                {
                    // Make a surrogate pair
                    // High surrogate
                    buffer[i++] = (char)(NextInt(0xd800, 0xdc00));
                    // Low surrogate
                    buffer[i] = (char)(NextInt(0xdc00, 0xe000));
                }
                else if (t <= 1)
                    buffer[i] = (char)(NextInt(0x80));
                else if (2 == t)
                    buffer[i] = (char)(NextInt(0x80, 0x800));
                else if (3 == t)
                    buffer[i] = (char)(NextInt(0x800, 0xd800));
                else if (4 == t)
                    buffer[i] = (char)(NextInt(0xe000, 0xffff));
            }

            buffer[end] = ' ';
            return 1 + end;
        }

        public virtual string GetString(int nTokens)
        {
            nTokens = nTokens != 0 ? nTokens : r.NextInt(4) + 1;
            // Half the time make a random UTF8 string
            if (r.NextBoolean())
                return GetUTF8String(nTokens);
            // avoid StringBuffer because it adds extra synchronization.
            char[] arr = new char[nTokens * 2];
            for (int i = 0; i < nTokens; i++)
            {
                arr[i * 2] = (char)(('A' + r.NextInt(10)));
                arr[i * 2 + 1] = ' ';
            }

            return new string (arr);
        }

        public virtual string GetUTF8String(int nTokens)
        {
            int upto = 0;
            DummyArrays.Fill(buffer, (char)(0));
            for (int i = 0; i < nTokens; i++)
                upto = AddUTF8Token(upto);
            return new string (buffer, 0, upto);
        }

        public virtual string GetIdString()
        {
            return Convert.ToString(@base + NextInt(range));
        }

        public virtual void IndexDoc()
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            FieldType customType1 = new FieldType(TextField.TYPE_STORED);
            customType1.SetTokenized(false);
            customType1.SetOmitNorms(true);
            List<Org.Apache.Lucene.Document.Field> fields = new List();
            string idString = GetIdString();
            Org.Apache.Lucene.Document.Field idField = NewField("id", idString, customType1);
            fields.Add(idField);
            int nFields = NextInt(maxFields);
            for (int i = 0; i < nFields; i++)
            {
                string fieldName = "f" + NextInt(100);
                // Use the same field type if we already added this field to the index
                FieldType fieldType = fieldTypes.ComputeIfAbsent(fieldName, ((fn) =>
                {
                    FieldType ft = new FieldType();
                    switch (NextInt(4))
                    {
                        case 0:
                            break;
                        case 1:
                            ft.SetStoreTermVectors(true);
                            break;
                        case 2:
                            ft.SetStoreTermVectors(true);
                            ft.SetStoreTermVectorPositions(true);
                            break;
                        case 3:
                            ft.SetStoreTermVectors(true);
                            ft.SetStoreTermVectorOffsets(true);
                            break;
                    }

                    switch (NextInt(4))
                    {
                        case 0:
                            ft.SetStored(true);
                            ft.SetOmitNorms(true);
                            ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
                            break;
                        case 1:
                            ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
                            ft.SetTokenized(true);
                            break;
                        case 2:
                            ft.SetStored(true);
                            ft.SetStoreTermVectors(false);
                            ft.SetStoreTermVectorOffsets(false);
                            ft.SetStoreTermVectorPositions(false);
                            break;
                        case 3:
                            ft.SetStored(true);
                            ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
                            ft.SetTokenized(true);
                            break;
                    }

                    ft.Freeze();
                    return ft;
                }));
                int nTokens = NextInt(3);
                nTokens = nTokens < 2 ? nTokens : bigFieldSize;
                fields.Add(NewField(fieldName, GetString(nTokens), fieldType));
            }

            if (sameFieldOrder)
            {
                Collections.Sort(fields, fieldNameComparator);
            }
            else
            {
                // random placement of id field also
                Collections.Swap(fields, NextInt(fields.Count), 0);
            }

            for (int i = 0; i < fields.Count; i++)
            {
                d.Add(fields[i]);
            }

            if (VERBOSE)
            {
                System.@out.Println(Thread.CurrentThread().GetName() + ": indexing id:" + idString);
            }

            w.UpdateDocument(new Term("id", idString), d);
            // System.out.println(Thread.currentThread().getName() + ": indexing "+d);
            docs.Put(idString, d);
        }

        public virtual void DeleteDoc()
        {
            string idString = GetIdString();
            if (VERBOSE)
            {
                System.@out.Println(Thread.CurrentThread().GetName() + ": del id:" + idString);
            }

            w.DeleteDocuments(new Term("id", idString));
            docs.Remove(idString);
        }

        public virtual void DeleteByQuery()
        {
            string idString = GetIdString();
            if (VERBOSE)
            {
                System.@out.Println(Thread.CurrentThread().GetName() + ": del query id:" + idString);
            }

            w.DeleteDocuments(new TermQuery(new Term("id", idString)));
            docs.Remove(idString);
        }

        public virtual void Run()
        {
            try
            {
                r = new Random(@base + range + seed);
                for (int i = 0; i < iterations; i++)
                {
                    int what = NextInt(100);
                    if (what < 5)
                    {
                        DeleteDoc();
                    }
                    else if (what < 10)
                    {
                        DeleteByQuery();
                    }
                    else
                    {
                        IndexDoc();
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }

            lock (this)
            {
                docs.Count;
            }
        }
    }
}
