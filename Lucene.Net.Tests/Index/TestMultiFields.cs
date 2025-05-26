using Org.Apache.Lucene.Document;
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

namespace Org.Apache.Lucene.Index;
public class TestMultiFields : LuceneTestCase
{
    public virtual void TestRandom()
    {
        int num = AtLeast(2);
        for (int iter = 0; iter < num; iter++)
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: iter=" + iter);
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new AnonymousFilterMergePolicy(NoMergePolicy.INSTANCE)));
            Dictionary<BytesRef, IList<int>> docs = new Dictionary();
            HashSet<int> deleted = new HashSet();
            IList<BytesRef> terms = new List();
            int numDocs = TestUtil.NextInt(Random(), 1, 100 * RANDOM_MULTIPLIER);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            Org.Apache.Lucene.Document.Field f = NewStringField("field", "", Field.Store.NO);
            doc.Add(f);
            Org.Apache.Lucene.Document.Field id = NewStringField("id", "", Field.Store.NO);
            doc.Add(id);
            bool onlyUniqueTerms = Random().NextBoolean();
            if (VERBOSE)
            {
                System.@out.Println("TEST: onlyUniqueTerms=" + onlyUniqueTerms + " numDocs=" + numDocs);
            }

            HashSet<BytesRef> uniqueTerms = new HashSet();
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
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: delete " + delID);
                    }
                }
            }

            if (VERBOSE)
            {
                IList<BytesRef> termsList = new List(uniqueTerms);
                Collections.Sort(termsList);
                System.@out.Println("TEST: terms in UTF-8 order:");
                foreach (BytesRef b in termsList)
                {
                    System.@out.Println("  " + UnicodeUtil.ToHexString(b.Utf8ToString()) + " " + b);
                    foreach (int docID in docs[b])
                    {
                        if (deleted.Contains(docID))
                        {
                            System.@out.Println("    " + docID + " (deleted)");
                        }
                        else
                        {
                            System.@out.Println("    " + docID);
                        }
                    }
                }
            }

            IndexReader reader = DirectoryReader.Open(w);
            w.Dispose();
            if (VERBOSE)
            {
                System.@out.Println("TEST: reader=" + reader);
            }

            Bits liveDocs = MultiBits.GetLiveDocs(reader);
            foreach (int delDoc in deleted)
            {
                AssertFalse(liveDocs[delDoc]);
            }

            for (int i = 0; i < 100; i++)
            {
                BytesRef term = terms[Random().NextInt(terms.Count)];
                if (VERBOSE)
                {
                    System.@out.Println("TEST: seek term=" + UnicodeUtil.ToHexString(term.Utf8ToString()) + " " + term);
                }

                PostingsEnum postingsEnum = TestUtil.Docs(Random(), reader, "field", term, null, PostingsEnum.NONE);
                AssertNotNull(postingsEnum);
                foreach (int docID in docs[term])
                {
                    AssertEquals(docID, postingsEnum.NextDoc());
                }

                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postingsEnum.NextDoc());
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    private sealed class AnonymousFilterMergePolicy : FilterMergePolicy
    {
        public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
        {
            // we can do this because we use NoMergePolicy (and dont merge to
            // "nothing")
            return true;
        }
    }

    public virtual void TestSeparateEnums()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        d.Add(NewStringField("f", "j", Field.Store.NO));
        w.AddDocument(d);
        w.Commit();
        w.AddDocument(d);
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        PostingsEnum d1 = TestUtil.Docs(Random(), r, "f", new BytesRef("j"), null, PostingsEnum.NONE);
        PostingsEnum d2 = TestUtil.Docs(Random(), r, "f", new BytesRef("j"), null, PostingsEnum.NONE);
        AssertEquals(0, d1.NextDoc());
        AssertEquals(0, d2.NextDoc());
        r.Dispose();
        dir.Dispose();
    }

    public virtual void TestTermDocsEnum()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        d.Add(NewStringField("f", "j", Field.Store.NO));
        w.AddDocument(d);
        w.Commit();
        w.AddDocument(d);
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        PostingsEnum de = MultiTerms.GetTermPostingsEnum(r, "f", new BytesRef("j"), (int)(PostingsEnum.FREQS));
        AssertEquals(0, de.NextDoc());
        AssertEquals(1, de.NextDoc());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, de.NextDoc());
        r.Dispose();
        dir.Dispose();
    }
}