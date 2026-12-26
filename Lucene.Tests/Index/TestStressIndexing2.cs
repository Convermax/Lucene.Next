using System.Collections.Concurrent;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestStressIndexing2 : LuceneTestCase
{
    internal int maxFields = 4;
    internal int bigFieldSize = 10;
    internal bool sameFieldOrder = false;
    internal int mergeFactor = 3;
    internal int maxBufferedDocs = 3;
    internal int seed = 0;
    private readonly ConcurrentDictionary<string, FieldType> fieldTypes = new ConcurrentDictionary<string, FieldType>();
    public virtual void TestRandomIWReader()
    {
        Directory dir = NewMaybeVirusCheckingDirectory();
        // TODO: verify equals using IW.getReader
        DocsAndWriter dw = IndexRandomIWReader(5, 3, 100, dir);
        DirectoryReader reader = DirectoryReader.Open(dw.writer);
        dw.writer.Commit();
        VerifyEquals(Random(), reader, dir, "id");
        reader.Dispose();
        dw.writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandom()
    {
        Directory dir1 = NewMaybeVirusCheckingDirectory();
        Directory dir2 = NewMaybeVirusCheckingDirectory();
        // mergeFactor=2; maxBufferedDocs=2; Map docs = indexRandom(1, 3, 2, dir1);
        bool doReaderPooling = Random().NextBoolean();
        Dictionary<string, Document> docs = IndexRandom(5, 3, 100, dir1, doReaderPooling);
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
            if (Verbose)
            {
                JavaSystem.Out.Println("\n\nTEST: top iter=" + i);
            }

            sameFieldOrder = Random().NextBoolean();
            mergeFactor = Random().NextInt(3) + 2;
            maxBufferedDocs = Random().NextInt(3) + 2;
            bool doReaderPooling = Random().NextBoolean();
            seed++;
            int nThreads = Random().NextInt(5) + 1;
            int iter = Random().NextInt(5) + 1;
            int range = Random().NextInt(20) + 1;
            Directory dir1 = NewDirectory();
            Directory dir2 = NewDirectory();
            if (Verbose)
            {
                JavaSystem.Out.Println("  nThreads=" + nThreads + " iter=" + iter + " range=" + range + " doPooling=" + doReaderPooling + " sameFieldOrder=" + sameFieldOrder + " mergeFactor=" + mergeFactor + " maxBufferedDocs=" + maxBufferedDocs);
            }

            Dictionary<string, Document> docs = IndexRandom(nThreads, iter, range, dir1, doReaderPooling);
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: index serial");
            }

            IndexSerial(Random(), docs, dir2);
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: verify");
            }

            VerifyEquals(dir1, dir2, "id");
            dir1.Dispose();
            dir2.Dispose();
        }
    }

    internal IndexingThread[] threads;
    private static readonly IComparer<IIndexableField> fieldNameComparator = Comparator.Comparing<IIndexableField, string>((f) => f.Name);
    public class DocsAndWriter
    {
        internal Dictionary<string, Document> docs;
        internal IndexWriter writer;
    }

    public virtual DocsAndWriter IndexRandomIWReader(int nThreads, int iterations, int range, Directory dir)
    {
        Dictionary<string, Document> docs = new Dictionary<string, Document>();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Create;
        iwc.RAMBufferSizeMB = 0.1;
        iwc.MaxBufferedDocs = maxBufferedDocs;
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter w = RandomIndexWriter.MockIndexWriter(dir, iwc, Random());
        w.Commit();
        LogMergePolicy lmp = (LogMergePolicy)w.Config.MergePolicy;
        w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        lmp.MergeFactor = mergeFactor;
        threads = new IndexingThread[nThreads];
        for (int i = 0; i < threads.Length; i++)
        {
            IndexingThread th = new IndexingThread(this);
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

    public virtual Dictionary<string, Document> IndexRandom(int nThreads, int iterations, int range, Directory dir, bool doReaderPooling)
    {
        Dictionary<string, Document> docs = new Dictionary<string, Document>();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Create;
        iwc.RAMBufferSizeMB = 0.1;
        iwc.MaxBufferedDocs = maxBufferedDocs;
        iwc.ReaderPooling = doReaderPooling;
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter w = RandomIndexWriter.MockIndexWriter(dir, iwc, Random());
        LogMergePolicy lmp = (LogMergePolicy)w.Config.MergePolicy;
        w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        lmp.MergeFactor = mergeFactor;
        threads = new IndexingThread[nThreads];
        for (int i = 0; i < threads.Length; i++)
        {
            IndexingThread th = new IndexingThread(this);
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

    public static void IndexSerial(Random random, Dictionary<string, Document> docs, Directory dir)
    {
        IndexWriterConfig iwc = LuceneTestCase.NewIndexWriterConfig(random, new MockAnalyzer(random));
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter w = new IndexWriter(dir, iwc);
        // index all docs in a single thread
        IEnumerator<Document> iter = docs.Values().GetEnumerator();
        while (iter.MoveNext())
        {
            Document d = iter.Current;
            List<IIndexableField> fields = new List<IIndexableField>();
            fields.AddAll(d.Fields);
            // put fields in same order each time
            Collections.Sort(fields, fieldNameComparator);
            Document d1 = new Document();
            for (int i = 0; i < fields.Count; i++)
            {
                d1.Add(fields[i]);
            }

            w.AddDocument(d1); // System.out.println("indexing "+d1);
        }

        w.Dispose();
    }

    public virtual void VerifyEquals(Random r, DirectoryReader r1, Directory dir2, string idField)
    {
        DirectoryReader r2 = DirectoryReader.Open(dir2);
        VerifyEquals(r1, r2, idField);
        r2.Dispose();
    }

    public virtual void VerifyEquals(Directory dir1, Directory dir2, string idField)
    {
        DirectoryReader r1 = DirectoryReader.Open(dir1);
        DirectoryReader r2 = DirectoryReader.Open(dir2);
        VerifyEquals(r1, r2, idField);
        r1.Dispose();
        r2.Dispose();
    }

    private static void PrintDocs(DirectoryReader r)
    {
        foreach (LeafReaderContext ctx in r.Leaves)
        {
            // TODO: improve this
            LeafReader sub = ctx.Reader;
            IBits liveDocs = sub.LiveDocs;
            StoredFields storedFields = sub.GetStoredFields();
            JavaSystem.Out.Println("  " + ((SegmentReader)sub).SegmentInfo);
            for (int docID = 0; docID < sub.MaxDoc; docID++)
            {
                Document doc = storedFields.GetDocument(docID);
                if (liveDocs == null || liveDocs[docID])
                {
                    JavaSystem.Out.Println("    docID=" + docID + " id:" + doc["id"]);
                }
                else
                {
                    JavaSystem.Out.Println("    DEL docID=" + docID + " id:" + doc["id"]);
                }
            }
        }
    }

    private static int NextNonDeletedDoc(PostingsEnum it, IBits liveDocs)
    {
        int doc = it.NextDoc();
        while (doc != DocIdSetIterator.NoMoreDocs && liveDocs != null && liveDocs[doc] == false)
        {
            doc = it.NextDoc();
        }

        return doc;
    }

    public virtual void VerifyEquals(DirectoryReader r1, DirectoryReader r2, string idField)
    {
        if (Verbose)
        {
            JavaSystem.Out.Println("\nr1 docs:");
            PrintDocs(r1);
            JavaSystem.Out.Println("\nr2 docs:");
            PrintDocs(r2);
        }

        if (r1.NumDocs != r2.NumDocs)
        {
            if (Asserts.Enabled && !false)
                throw new InvalidOperationException("r1.numDocs()=" + r1.NumDocs + " vs r2.numDocs()=" + r2.NumDocs);
        }

        bool hasDeletes = !(r1.MaxDoc == r2.MaxDoc && r1.NumDocs == r1.MaxDoc);
        // r2 id to r1 id mapping
        int[] r2r1 = new int[r2.MaxDoc];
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

        TermsEnum termsEnum = terms1.GetIterator();
        IBits liveDocs1 = MultiBits.GetLiveDocs(r1);
        IBits liveDocs2 = MultiBits.GetLiveDocs(r2);
        Terms terms2 = MultiTerms.GetTerms(r2, idField);
        if (terms2 == null)
        {
            // make sure r1 is in fact empty (eg has only all
            // deleted docs):
            IBits liveDocs = MultiBits.GetLiveDocs(r1);
            PostingsEnum docs = null;
            while (termsEnum.Next() != null)
            {
                docs = TestUtil.Docs(Random(), termsEnum, docs, PostingsEnum.None);
                while (NextNonDeletedDoc(docs, liveDocs) != DocIdSetIterator.NoMoreDocs)
                {
                    Fail("r1 is not empty but r2 is");
                }
            }

            return;
        }

        TermsEnum termsEnum2 = terms2.GetIterator();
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

            termDocs1 = TestUtil.Docs(Random(), termsEnum, termDocs1, PostingsEnum.None);
            if (termsEnum2.SeekExact(term))
            {
                termDocs2 = TestUtil.Docs(Random(), termsEnum2, termDocs2, PostingsEnum.None);
            }
            else
            {
                termDocs2 = null;
            }

            if (NextNonDeletedDoc(termDocs1, liveDocs1) == DocIdSetIterator.NoMoreDocs)
            {
                // This doc is deleted and wasn't replaced
                AssertTrue(termDocs2 == null || NextNonDeletedDoc(termDocs2, liveDocs2) == DocIdSetIterator.NoMoreDocs);
                continue;
            }

            int id1 = termDocs1.DocID;
            AssertEquals(DocIdSetIterator.NoMoreDocs, NextNonDeletedDoc(termDocs1, liveDocs1));
            AssertTrue(NextNonDeletedDoc(termDocs2, liveDocs2) != DocIdSetIterator.NoMoreDocs);
            int id2 = termDocs2.DocID;
            AssertEquals(DocIdSetIterator.NoMoreDocs, NextNonDeletedDoc(termDocs2, liveDocs2));
            r2r1[id2] = id1;
            // verify stored fields are equivalent
            try
            {
                VerifyEquals(r1.GetStoredFields().GetDocument(id1), r2.GetStoredFields().GetDocument(id2));
            }
            catch (Exception)
            {
                JavaSystem.Out.Println("FAILED id=" + term + " id1=" + id1 + " id2=" + id2 + " term=" + term);
                JavaSystem.Out.Println("  d1=" + r1.GetStoredFields().GetDocument(id1));
                JavaSystem.Out.Println("  d2=" + r2.GetStoredFields().GetDocument(id2));
                throw;
            }

            try
            {
                // verify term vectors are equivalent
                VerifyEquals(r1.GetTermVectors()[id1], r2.GetTermVectors()[id2]);
            }
            catch (Exception)
            {
                JavaSystem.Out.Println("FAILED id=" + term + " id1=" + id1 + " id2=" + id2);
                Fields tv1 = r1.GetTermVectors()[id1];
                JavaSystem.Out.Println("  d1=" + tv1);
                if (tv1 != null)
                {
                    PostingsEnum dpEnum = null;
                    PostingsEnum dEnum = null;
                    foreach (string field in tv1)
                    {
                        JavaSystem.Out.Println("    " + field + ":");
                        Terms terms3 = tv1.GetTerms(field);
                        AssertNotNull(terms3);
                        TermsEnum termsEnum3 = terms3.GetIterator();
                        BytesRef term2;
                        while ((term2 = termsEnum3.Next()) != null)
                        {
                            JavaSystem.Out.Println("      " + term2.Utf8ToString() + ": freq=" + termsEnum3.TotalTermFreq);
                            dpEnum = termsEnum3.GetPostings(dpEnum, PostingsEnum.All);
                            if (terms3.HasPositions)
                            {
                                AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
                                int freq = dpEnum.Freq;
                                JavaSystem.Out.Println("        doc=" + dpEnum.DocID + " freq=" + freq);
                                for (int posUpto = 0; posUpto < freq; posUpto++)
                                {
                                    JavaSystem.Out.Println("          pos=" + dpEnum.NextPosition());
                                }
                            }
                            else
                            {
                                dEnum = TestUtil.Docs(Random(), termsEnum3, dEnum, PostingsEnum.Freqs);
                                AssertNotNull(dEnum);
                                AssertTrue(dEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
                                int freq = dEnum.Freq;
                                JavaSystem.Out.Println("        doc=" + dEnum.DocID + " freq=" + freq);
                            }
                        }
                    }
                }

                Fields tv2 = r2.GetTermVectors()[id2];
                JavaSystem.Out.Println("  d2=" + tv2);
                if (tv2 != null)
                {
                    PostingsEnum dpEnum = null;
                    PostingsEnum dEnum = null;
                    foreach (string field in tv2)
                    {
                        JavaSystem.Out.Println("    " + field + ":");
                        Terms terms3 = tv2.GetTerms(field);
                        AssertNotNull(terms3);
                        TermsEnum termsEnum3 = terms3.GetIterator();
                        BytesRef term2;
                        while ((term2 = termsEnum3.Next()) != null)
                        {
                            JavaSystem.Out.Println("      " + term2.Utf8ToString() + ": freq=" + termsEnum3.TotalTermFreq);
                            dpEnum = termsEnum3.GetPostings(dpEnum, PostingsEnum.All);
                            if (dpEnum != null)
                            {
                                AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
                                int freq = dpEnum.Freq;
                                JavaSystem.Out.Println("        doc=" + dpEnum.DocID + " freq=" + freq);
                                for (int posUpto = 0; posUpto < freq; posUpto++)
                                {
                                    JavaSystem.Out.Println("          pos=" + dpEnum.NextPosition());
                                }
                            }
                            else
                            {
                                dEnum = TestUtil.Docs(Random(), termsEnum3, dEnum, PostingsEnum.Freqs);
                                AssertNotNull(dEnum);
                                AssertTrue(dEnum.NextDoc() != DocIdSetIterator.NoMoreDocs);
                                int freq = dEnum.Freq;
                                JavaSystem.Out.Println("        doc=" + dEnum.DocID + " freq=" + freq);
                            }
                        }
                    }
                }

                throw;
            }
        }

        // System.out.println("TEST: done match id");
        // Verify postings
        // System.out.println("TEST: create te1");
        IEnumerator<string> fields1Enum = FieldInfos.GetIndexedFields(r1).Stream().Sorted().GetEnumerator();
        IEnumerator<string> fields2Enum = FieldInfos.GetIndexedFields(r2).Stream().Sorted().GetEnumerator();
        string field1 = null, field2 = null;
        TermsEnum termsEnum1 = null;
        termsEnum2 = null;
        PostingsEnum docs1 = null, docs2 = null;
        // pack both doc and freq into single element for easy sorting
        long[] info1 = new long[r1.NumDocs];
        long[] info2 = new long[r2.NumDocs];
        for (; ; )
        {
            BytesRef term1 = null, term2 = null;
            // iterate until we get some docs
            int len1;
            for (; ; )
            {
                len1 = 0;
                if (termsEnum1 == null)
                {
                    if (!fields1Enum.MoveNext())
                    {
                        break;
                    }

                    field1 = fields1Enum.Current;
                    Terms terms = MultiTerms.GetTerms(r1, field1);
                    if (terms == null)
                    {
                        continue;
                    }

                    termsEnum1 = terms.GetIterator();
                }

                term1 = termsEnum1.Next();
                if (term1 == null)
                {
                    // no more terms in this field
                    termsEnum1 = null;
                    continue;
                }

                // System.out.println("TEST: term1=" + term1);
                docs1 = TestUtil.Docs(Random(), termsEnum1, docs1, PostingsEnum.Freqs);
                while (docs1.NextDoc() != DocIdSetIterator.NoMoreDocs)
                {
                    int d = docs1.DocID;
                    if (liveDocs1 != null && liveDocs1[d] == false)
                    {
                        continue;
                    }

                    int f = docs1.Freq;
                    info1[len1] = (((long)d) << 32) | f;
                    len1++;
                }

                if (len1 > 0)
                    break;
            }

            // iterate until we get some docs
            int len2;
            for (; ; )
            {
                len2 = 0;
                if (termsEnum2 == null)
                {
                    if (!fields2Enum.MoveNext())
                    {
                        break;
                    }

                    field2 = fields2Enum.Current;
                    Terms terms = MultiTerms.GetTerms(r2, field2);
                    if (terms == null)
                    {
                        continue;
                    }

                    termsEnum2 = terms.GetIterator();
                }

                term2 = termsEnum2.Next();
                if (term2 == null)
                {
                    // no more terms in this field
                    termsEnum2 = null;
                    continue;
                }

                // System.out.println("TEST: term1=" + term1);
                docs2 = TestUtil.Docs(Random(), termsEnum2, docs2, PostingsEnum.Freqs);
                while (docs2.NextDoc() != DocIdSetIterator.NoMoreDocs)
                {
                    if (liveDocs2 != null && liveDocs2[docs2.DocID] == false)
                    {
                        continue;
                    }

                    int d = r2r1[docs2.DocID];
                    int f = docs2.Freq;
                    info2[len2] = (((long)d) << 32) | f;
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
                AssertEquals(termsEnum1.DocFreq, termsEnum2.DocFreq);
            AssertEquals("len1=" + len1 + " len2=" + len2 + " deletes?=" + hasDeletes, term1, term2);
            // sort info2 to get it into ascending docid
            Arrays.Sort(info2, 0, len2);
            // now compare
            for (int i = 0; i < len1; i++)
            {
                AssertEquals("i=" + i + " len=" + len1 + " d1=" + (info1[i] >>> 32) + " f1=" + (info1[i] & int.MaxValue) + " d2=" + (info2[i] >>> 32) + " f2=" + (info2[i] & int.MaxValue) + " field=" + field1 + " term=" + term1.Utf8ToString(), info1[i], info2[i]);
            }
        }
    }

    public static void VerifyEquals(Document d1, Document d2)
    {
        IList<IIndexableField> ff1 = new List<IIndexableField>(d1.Fields);
        IList<IIndexableField> ff2 = new List<IIndexableField>(d2.Fields);
        Collections.Sort(ff1, fieldNameComparator);
        Collections.Sort(ff2, fieldNameComparator);
        AssertEquals(JavaText.Format(ff1) + " : " + JavaText.Format(ff2), ff1.Count, ff2.Count);
        for (int i = 0; i < ff1.Count; i++)
        {
            IIndexableField f1 = ff1[i];
            IIndexableField f2 = ff2[i];
            if (f1.BinaryValue != null)
            {
                if (Asserts.Enabled && !(f2.BinaryValue != null))
                    throw new InvalidOperationException("(f2.BinaryValue()!=null)");
            }
            else
            {
                string s1 = f1.StringValue;
                string s2 = f2.StringValue;
                AssertEquals(JavaText.Format(ff1) + " : " + JavaText.Format(ff2), s1, s2);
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
            Terms terms1 = d1.GetTerms(field1);
            AssertNotNull(terms1);
            TermsEnum termsEnum1 = terms1.GetIterator();
            Terms terms2 = d2.GetTerms(field2);
            AssertNotNull(terms2);
            TermsEnum termsEnum2 = terms2.GetIterator();
            PostingsEnum dpEnum1 = null;
            PostingsEnum dpEnum2 = null;
            PostingsEnum dEnum1 = null;
            PostingsEnum dEnum2 = null;
            BytesRef term1;
            while ((term1 = termsEnum1.Next()) != null)
            {
                BytesRef term2 = termsEnum2.Next();
                AssertEquals(term1, term2);
                AssertEquals(termsEnum1.TotalTermFreq, termsEnum2.TotalTermFreq);
                dpEnum1 = termsEnum1.GetPostings(dpEnum1, PostingsEnum.All);
                dpEnum2 = termsEnum2.GetPostings(dpEnum2, PostingsEnum.All);
                if (terms1.HasPositions)
                {
                    AssertTrue(terms2.HasPositions);
                    int docID1 = dpEnum1.NextDoc();
                    dpEnum2.NextDoc();
                    // docIDs are not supposed to be equal
                    // int docID2 = dpEnum2.nextDoc();
                    // assertEquals(docID1, docID2);
                    AssertTrue(docID1 != DocIdSetIterator.NoMoreDocs);
                    int freq1 = dpEnum1.Freq;
                    int freq2 = dpEnum2.Freq;
                    AssertEquals(freq1, freq2);
                    for (int posUpto = 0; posUpto < freq1; posUpto++)
                    {
                        int pos1 = dpEnum1.NextPosition();
                        int pos2 = dpEnum2.NextPosition();
                        AssertEquals(pos1, pos2);
                        if (terms1.HasOffsets)
                        {
                            AssertTrue(terms2.HasOffsets);
                            AssertEquals(dpEnum1.StartOffset, dpEnum2.StartOffset);
                            AssertEquals(dpEnum1.EndOffset, dpEnum2.EndOffset);
                        }
                    }

                    AssertEquals(DocIdSetIterator.NoMoreDocs, dpEnum1.NextDoc());
                    AssertEquals(DocIdSetIterator.NoMoreDocs, dpEnum2.NextDoc());
                }
                else
                {
                    dEnum1 = TestUtil.Docs(Random(), termsEnum1, dEnum1, PostingsEnum.Freqs);
                    dEnum2 = TestUtil.Docs(Random(), termsEnum2, dEnum2, PostingsEnum.Freqs);
                    AssertNotNull(dEnum1);
                    AssertNotNull(dEnum2);
                    int docID1 = dEnum1.NextDoc();
                    dEnum2.NextDoc();
                    // docIDs are not supposed to be equal
                    // int docID2 = dEnum2.nextDoc();
                    // assertEquals(docID1, docID2);
                    AssertTrue(docID1 != DocIdSetIterator.NoMoreDocs);
                    int freq1 = dEnum1.Freq;
                    int freq2 = dEnum2.Freq;
                    AssertEquals(freq1, freq2);
                    AssertEquals(DocIdSetIterator.NoMoreDocs, dEnum1.NextDoc());
                    AssertEquals(DocIdSetIterator.NoMoreDocs, dEnum2.NextDoc());
                }
            }

            AssertNull(termsEnum2.Next());
        }

        AssertFalse(fieldsEnum2.MoveNext());
    }

    internal class IndexingThread : ThreadWrapper
    {
        public IndexingThread(TestStressIndexing2 pclass)
        {
            this.pclass = pclass;
        }

        internal IndexWriter w;
        internal int @base;
        internal int range;
        internal int iterations;
        internal Dictionary<string, Document> docs = new Dictionary<string, Document>();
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
                char[] newBuffer = new char[(int)((1 + end) * 1.25)];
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
                    buffer[i++] = (char)NextInt(0xd800, 0xdc00);
                    // Low surrogate
                    buffer[i] = (char)NextInt(0xdc00, 0xe000);
                }
                else if (t <= 1)
                    buffer[i] = (char)NextInt(0x80);
                else if (2 == t)
                    buffer[i] = (char)NextInt(0x80, 0x800);
                else if (3 == t)
                    buffer[i] = (char)NextInt(0x800, 0xd800);
                else if (4 == t)
                    buffer[i] = (char)NextInt(0xe000, 0xffff);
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
                arr[i * 2] = (char)('A' + r.NextInt(10));
                arr[i * 2 + 1] = ' ';
            }

            return new string(arr);
        }

        public virtual string GetUTF8String(int nTokens)
        {
            int upto = 0;
            Arrays.Fill(buffer, (char)0);
            for (int i = 0; i < nTokens; i++)
                upto = AddUTF8Token(upto);
            return new string(buffer, 0, upto);
        }

        public virtual string GetIdString()
        {
            return Convert.ToString(@base + NextInt(range));
        }

        public virtual void IndexDoc()
        {
            Document d = new Document();
            FieldType customType1 = new FieldType(TextField.TypeStored);
            customType1.IsTokenized = false;
            customType1.OmitNorms = true;
            List<Field> fields = new List<Field>();
            string idString = GetIdString();
            Field idField = NewField("id", idString, customType1);
            fields.Add(idField);
            int nFields = NextInt(this.pclass.maxFields);
            for (int i = 0; i < nFields; i++)
            {
                string fieldName = "f" + NextInt(100);
                // Use the same field type if we already added this field to the index
                FieldType fieldType = this.pclass.fieldTypes.ComputeIfAbsent(fieldName, (_) =>
                {
                    FieldType ft = new FieldType();
                    switch (NextInt(4))
                    {
                        case 0:
                            break;
                        case 1:
                            ft.StoreTermVectors = true;
                            break;
                        case 2:
                            ft.StoreTermVectors = true;
                            ft.StoreTermVectorPositions = true;
                            break;
                        case 3:
                            ft.StoreTermVectors = true;
                            ft.StoreTermVectorOffsets = true;
                            break;
                    }

                    switch (NextInt(4))
                    {
                        case 0:
                            ft.IsStored = true;
                            ft.OmitNorms = true;
                            ft.IndexOptions = IndexOptions.DocsAndFreqsAndPositions;
                            break;
                        case 1:
                            ft.IndexOptions = IndexOptions.DocsAndFreqsAndPositions;
                            ft.IsTokenized = true;
                            break;
                        case 2:
                            ft.IsStored = true;
                            ft.StoreTermVectors = false;
                            ft.StoreTermVectorOffsets = false;
                            ft.StoreTermVectorPositions = false;
                            break;
                        case 3:
                            ft.IsStored = true;
                            ft.IndexOptions = IndexOptions.DocsAndFreqsAndPositions;
                            ft.IsTokenized = true;
                            break;
                    }

                    ft.Freeze();
                    return ft;
                });
                int nTokens = NextInt(3);
                nTokens = nTokens < 2 ? nTokens : this.pclass.bigFieldSize;
                fields.Add(NewField(fieldName, GetString(nTokens), fieldType));
            }

            if (this.pclass.sameFieldOrder)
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

            if (Verbose)
            {
                JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": indexing id:" + idString);
            }

            w.UpdateDocument(new Term("id", idString), d);
            // System.out.println(Thread.currentThread().getName() + ": indexing "+d);
            docs.Put(idString, d);
        }

        public virtual void DeleteDoc()
        {
            string idString = GetIdString();
            if (Verbose)
            {
                JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": del id:" + idString);
            }

            w.DeleteDocuments(new Term("id", idString));
            docs.Remove(idString);
        }

        public virtual void DeleteByQuery()
        {
            string idString = GetIdString();
            if (Verbose)
            {
                JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": del query id:" + idString);
            }

            w.DeleteDocuments(new TermQuery(new Term("id", idString)));
            docs.Remove(idString);
        }

        public override void Run()
        {
            try
            {
                r = new Random(@base + range + this.pclass.seed);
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
                throw new Exception(nameof(Exception), e);
            }

            lock (this)
            {
                int dummy = docs.Count;
            }
        }

        private readonly TestStressIndexing2 pclass;
    }
}
