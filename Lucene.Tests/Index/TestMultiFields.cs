using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestMultiFields : LuceneTestCase
{
    public virtual void TestRandom()
    {
        int num = AtLeast(2);
        for (int iter = 0; iter < num; iter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: iter=" + iter);
            }

            Directory dir = NewDirectory();
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.MergePolicy = new AnonymousFilterMergePolicy(NoMergePolicy.Instance);
            IndexWriter w = new IndexWriter(dir, iwc);
            Dictionary<BytesRef, IList<int>> docs = new Dictionary<BytesRef, IList<int>>();
            HashSet<int> deleted = new HashSet<int>();
            IList<BytesRef> terms = new List<BytesRef>();
            int numDocs = TestUtil.NextInt(Random(), 1, 100 * RandomMultiplier);
            Document doc = new Document();
            Field f = NewStringField("field", "", Field.Store.No);
            doc.Add(f);
            Field id = NewStringField("id", "", Field.Store.No);
            doc.Add(id);
            bool onlyUniqueTerms = Random().NextBoolean();
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: onlyUniqueTerms=" + onlyUniqueTerms + " numDocs=" + numDocs);
            }

            HashSet<BytesRef> uniqueTerms = new HashSet<BytesRef>();
            for (int i = 0; i < numDocs; i++)
            {
                if (!onlyUniqueTerms && Random().NextBoolean() && terms.Count > 0)
                {
                    // re-use existing term
                    BytesRef term = terms[Random().NextInt(terms.Count)];
                    docs[term].Add(i);
                    f.SetStringValue(term.Utf8ToString());
                }
                else
                {
                    string s = TestUtil.RandomUnicodeString(Random(), 10);
                    BytesRef term = new BytesRef(s);
                    if (!docs.ContainsKey(term))
                    {
                        docs.Put(term, new List<int>());
                    }

                    docs[term].Add(i);
                    terms.Add(term);
                    uniqueTerms.Add(term);
                    f.SetStringValue(s);
                }

                id.SetStringValue("" + i);
                w.AddDocument(doc);
                if (Random().NextInt(4) == 1)
                {
                    w.Commit();
                }

                if (i > 0 && Random().NextInt(20) == 1)
                {
                    int delID = Random().NextInt(i);
                    deleted.Add(delID);
                    w.DeleteDocuments(new Term("id", "" + delID));
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("TEST: delete " + delID);
                    }
                }
            }

            if (Verbose)
            {
                IList<BytesRef> termsList = new List<BytesRef>(uniqueTerms);
                Collections.Sort(termsList);
                JavaSystem.Out.Println("TEST: terms in UTF-8 order:");
                foreach (BytesRef b in termsList)
                {
                    JavaSystem.Out.Println("  " + UnicodeUtil.ToHexString(b.Utf8ToString()) + " " + b);
                    foreach (int docID in docs[b])
                    {
                        if (deleted.Contains(docID))
                        {
                            JavaSystem.Out.Println("    " + docID + " (deleted)");
                        }
                        else
                        {
                            JavaSystem.Out.Println("    " + docID);
                        }
                    }
                }
            }

            IndexReader reader = DirectoryReader.Open(w);
            w.Dispose();
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: reader=" + reader);
            }

            IBits liveDocs = MultiBits.GetLiveDocs(reader);
            foreach (int delDoc in deleted)
            {
                AssertFalse(liveDocs[delDoc]);
            }

            for (int i = 0; i < 100; i++)
            {
                BytesRef term = terms[Random().NextInt(terms.Count)];
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: seek term=" + UnicodeUtil.ToHexString(term.Utf8ToString()) + " " + term);
                }

                PostingsEnum postingsEnum = TestUtil.Docs(Random(), reader, "field", term, null, PostingsEnum.None);
                AssertNotNull(postingsEnum);
                foreach (int docID in docs[term])
                {
                    AssertEquals(docID, postingsEnum.NextDoc());
                }

                AssertEquals(DocIdSetIterator.NoMoreDocs, postingsEnum.NextDoc());
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    private sealed class AnonymousFilterMergePolicy : FilterMergePolicy
    {
        public AnonymousFilterMergePolicy(MergePolicy @in) : base(@in)
        {
        }

        public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
        {
            // we can do this because we use NoMergePolicy (and dont merge to
            // "nothing")
            return true;
        }
    }

    public virtual void TestSeparateEnums()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document d = new Document();
        d.Add(NewStringField("f", "j", Field.Store.No));
        w.AddDocument(d);
        w.Commit();
        w.AddDocument(d);
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        PostingsEnum d1 = TestUtil.Docs(Random(), r, "f", new BytesRef("j"), null, PostingsEnum.None);
        PostingsEnum d2 = TestUtil.Docs(Random(), r, "f", new BytesRef("j"), null, PostingsEnum.None);
        AssertEquals(0, d1.NextDoc());
        AssertEquals(0, d2.NextDoc());
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestTermDocsEnum()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document d = new Document();
        d.Add(NewStringField("f", "j", Field.Store.No));
        w.AddDocument(d);
        w.Commit();
        w.AddDocument(d);
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        PostingsEnum de = MultiTerms.GetTermPostingsEnum(r, "f", new BytesRef("j"), (int)PostingsEnum.Freqs);
        AssertEquals(0, de.NextDoc());
        AssertEquals(1, de.NextDoc());
        AssertEquals(DocIdSetIterator.NoMoreDocs, de.NextDoc());
        r.Dispose();
        dir.Dispose();
    }
}
