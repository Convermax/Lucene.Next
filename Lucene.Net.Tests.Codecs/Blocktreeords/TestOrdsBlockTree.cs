using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Codecs.Blocktreeords;
public class TestOrdsBlockTree : BasePostingsFormatTestCase
{
    private readonly Codec codec = TestUtil.AlwaysPostingsFormat(new BlockTreeOrdsPostingsFormat());
    protected override Codec GetCodec()
    {
        return codec;
    }

    public virtual void TestBasic()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a b c", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(r, "field").GetEnumerator();
        // Test next()
        AssertEquals(new BytesRef("a"), te.Next());
        AssertEquals(0L, te.Ord());
        AssertEquals(new BytesRef("b"), te.Next());
        AssertEquals(1L, te.Ord());
        AssertEquals(new BytesRef("c"), te.Next());
        AssertEquals(2L, te.Ord());
        AssertNull(te.Next());
        // Test seekExact by term
        AssertTrue(te.SeekExact(new BytesRef("b")));
        AssertEquals(1, te.Ord());
        AssertTrue(te.SeekExact(new BytesRef("a")));
        AssertEquals(0, te.Ord());
        AssertTrue(te.SeekExact(new BytesRef("c")));
        AssertEquals(2, te.Ord());
        // Test seekExact by ord
        te.SeekExact(1);
        AssertEquals(new BytesRef("b"), te.Term());
        te.SeekExact(0);
        AssertEquals(new BytesRef("a"), te.Term());
        te.SeekExact(2);
        AssertEquals(new BytesRef("c"), te.Term());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestTwoBlocks()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        IList<string> terms = new List();
        for (int i = 0; i < 36; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            string term = "" + (char)((97 + i));
            terms.Add(term);
            if (VERBOSE)
            {
                System.@out.Println("i=" + i + " term=" + term);
            }

            doc.Add(NewTextField("field", term, Field.Store.NO));
            w.AddDocument(doc);
        }

        for (int i = 0; i < 36; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            string term = "m" + (char)((97 + i));
            terms.Add(term);
            if (VERBOSE)
            {
                System.@out.Println("i=" + i + " term=" + term);
            }

            doc.Add(NewTextField("field", term, Field.Store.NO));
            w.AddDocument(doc);
        }

        if (VERBOSE)
        {
            System.@out.Println("TEST: now forceMerge");
        }

        w.ForceMerge(1);
        IndexReader r = w.GetReader();
        Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(r, "field").GetEnumerator();
        AssertTrue(te.SeekExact(new BytesRef("mo")));
        AssertEquals(27, te.Ord());
        te.SeekExact(54);
        AssertEquals(new BytesRef("s"), te.Term());
        Collections.Sort(terms);
        for (int i = terms.Count - 1; i >= 0; i--)
        {
            te.SeekExact(i);
            AssertEquals(i, te.Ord());
            AssertEquals(terms[i], te.Term().Utf8ToString());
        }

        int iters = AtLeast(1000);
        for (int iter = 0; iter < iters; iter++)
        {
            int ord = Random().NextInt(terms.Count);
            BytesRef term = new BytesRef(terms[ord]);
            if (Random().NextBoolean())
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: iter=" + iter + " seek to ord=" + ord + " of " + terms.Count);
                }

                te.SeekExact(ord);
            }
            else
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: iter=" + iter + " seek to term=" + terms[ord] + " ord=" + ord + " of " + terms.Count);
                }

                te.SeekExact(term);
            }

            AssertEquals(ord, te.Ord());
            AssertEquals(term, te.Term());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestThreeBlocks()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        IList<string> terms = new List();
        for (int i = 0; i < 36; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            string term = "" + (char)((97 + i));
            terms.Add(term);
            if (VERBOSE)
            {
                System.@out.Println("i=" + i + " term=" + term);
            }

            doc.Add(NewTextField("field", term, Field.Store.NO));
            w.AddDocument(doc);
        }

        for (int i = 0; i < 36; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            string term = "m" + (char)((97 + i));
            terms.Add(term);
            if (VERBOSE)
            {
                System.@out.Println("i=" + i + " term=" + term);
            }

            doc.Add(NewTextField("field", term, Field.Store.NO));
            w.AddDocument(doc);
        }

        for (int i = 0; i < 36; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            string term = "mo" + (char)((97 + i));
            terms.Add(term);
            if (VERBOSE)
            {
                System.@out.Println("i=" + i + " term=" + term);
            }

            doc.Add(NewTextField("field", term, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader r = w.GetReader();
        Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(r, "field").GetEnumerator();
        if (VERBOSE)
        {
            while (te.Next() != null)
            {
                System.@out.Println("TERM: " + te.Ord() + " " + te.Term().Utf8ToString());
            }
        }

        AssertTrue(te.SeekExact(new BytesRef("mo")));
        AssertEquals(27, te.Ord());
        te.SeekExact(90);
        AssertEquals(new BytesRef("s"), te.Term());
        TestEnum(te, terms);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private void TestEnum(Org.Apache.Lucene.Index.TermsEnum te, IList<string> terms)
    {
        Collections.Sort(terms);
        for (int i = terms.Count - 1; i >= 0; i--)
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: seek to ord=" + i);
            }

            te.SeekExact(i);
            AssertEquals(i, te.Ord());
            AssertEquals(terms[i], te.Term().Utf8ToString());
        }

        int iters = AtLeast(1000);
        for (int iter = 0; iter < iters; iter++)
        {
            int ord = Random().NextInt(terms.Count);
            if (Random().NextBoolean())
            {
                te.SeekExact(ord);
                AssertEquals(terms[ord], te.Term().Utf8ToString());
            }
            else
            {
                te.SeekExact(new BytesRef(terms[ord]));
                AssertEquals(ord, te.Ord());
            }
        }
    }

    public virtual void TestFloorBlocks()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 128; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            string term = "" + (char)(i);
            if (VERBOSE)
            {
                System.@out.Println("i=" + i + " term=" + term + " bytes=" + new BytesRef(term));
            }

            doc.Add(NewStringField("field", term, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader r = DirectoryReader.Open(w);
        Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(r, "field").GetEnumerator();
        if (VERBOSE)
        {
            BytesRef term;
            while ((term = te.Next()) != null)
            {
                System.@out.Println("  " + te.Ord() + ": " + term.Utf8ToString());
            }
        }

        AssertTrue(te.SeekExact(new BytesRef("a")));
        AssertEquals(97, te.Ord());
        te.SeekExact(98);
        AssertEquals(new BytesRef("b"), te.Term());
        AssertTrue(te.SeekExact(new BytesRef("z")));
        AssertEquals(122, te.Ord());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNonRootFloorBlocks()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        IList<string> terms = new List();
        for (int i = 0; i < 36; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            string term = "" + (char)((97 + i));
            terms.Add(term);
            if (VERBOSE)
            {
                System.@out.Println("i=" + i + " term=" + term);
            }

            doc.Add(NewStringField("field", term, Field.Store.NO));
            w.AddDocument(doc);
        }

        for (int i = 0; i < 128; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            string term = "m" + (char)(i);
            terms.Add(term);
            if (VERBOSE)
            {
                System.@out.Println("i=" + i + " term=" + term + " bytes=" + new BytesRef(term));
            }

            doc.Add(NewStringField("field", term, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader r = DirectoryReader.Open(w);
        Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(r, "field").GetEnumerator();
        BytesRef term;
        int ord = 0;
        while ((term = te.Next()) != null)
        {
            if (VERBOSE)
            {
                System.@out.Println("TEST: " + te.Ord() + ": " + term.Utf8ToString());
            }

            AssertEquals(ord, te.Ord());
            ord++;
        }

        TestEnum(te, terms);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSeveralNonRootBlocks()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        IList<string> terms = new List();
        for (int i = 0; i < 30; i++)
        {
            for (int j = 0; j < 30; j++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                string term = "" + (char)((97 + i)) + (char)((97 + j));
                terms.Add(term);
                if (VERBOSE)
                {
                    System.@out.Println("term=" + term);
                }

                doc.Add(NewTextField("body", term, Field.Store.NO));
                w.AddDocument(doc);
            }
        }

        w.ForceMerge(1);
        IndexReader r = DirectoryReader.Open(w);
        Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(r, "body").GetEnumerator();
        for (int i = 0; i < 30; i++)
        {
            for (int j = 0; j < 30; j++)
            {
                string term = "" + (char)((97 + i)) + (char)((97 + j));
                if (VERBOSE)
                {
                    System.@out.Println("TEST: check term=" + term);
                }

                AssertEquals(term, te.Next().Utf8ToString());
                AssertEquals(30 * i + j, te.Ord());
            }
        }

        TestEnum(te, terms);
        te.SeekExact(0);
        AssertEquals("aa", te.Term().Utf8ToString());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSeekCeilNotFound()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        // Get empty string in there!
        doc.Add(NewStringField("field", "", Field.Store.NO));
        w.AddDocument(doc);
        for (int i = 0; i < 36; i++)
        {
            doc = new Org.Apache.Lucene.Document.Document();
            string term = "" + (char)((97 + i));
            string term2 = "a" + (char)((97 + i));
            doc.Add(NewStringField("field", term, Field.Store.NO));
            doc.Add(NewStringField("field", term2, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader r = w.GetReader();
        Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(r, "field").GetEnumerator();
        AssertEquals(TermsEnum.SeekStatus.NOT_FOUND, te.SeekCeil(new BytesRef(new byte[] { 0x22 })));
        AssertEquals("a", te.Term().Utf8ToString());
        AssertEquals(1L, te.Ord());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}