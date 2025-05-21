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
public class TestDocCount : LuceneTestCase
{
    public virtual void TestSimple()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; i++)
        {
            iw.AddDocument(Doc());
        }

        IndexReader ir = iw.GetReader();
        VerifyCount(ir);
        ir.Dispose();
        iw.ForceMerge(1);
        ir = iw.GetReader();
        VerifyCount(ir);
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    private Org.Apache.Lucene.Document.Document Doc()
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        int numFields = TestUtil.NextInt(Random(), 1, 10);
        for (int i = 0; i < numFields; i++)
        {
            doc.Add(NewStringField("" + TestUtil.NextInt(Random(), 'a', 'z'), "" + TestUtil.NextInt(Random(), 'a', 'z'), Field.Store.NO));
        }

        return doc;
    }

    private void VerifyCount(IndexReader ir)
    {
        Collection<string> fields = FieldInfos.GetIndexedFields(ir);
        foreach (string field in fields)
        {
            Terms terms = MultiTerms.GetTerms(ir, field);
            if (terms == null)
            {
                continue;
            }

            int docCount = terms.GetDocCount();
            FixedBitSet visited = new FixedBitSet(ir.MaxDoc());
            Org.Apache.Lucene.Index.TermsEnum te = terms.GetEnumerator();
            while (te.Next() != null)
            {
                PostingsEnum de = TestUtil.Docs(Random(), te, null, PostingsEnum.NONE);
                while (de.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    visited.Set(de.DocID());
                }
            }

            AssertEquals(visited.Cardinality(), docCount);
        }
    }
}