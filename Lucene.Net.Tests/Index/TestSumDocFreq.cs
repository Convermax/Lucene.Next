using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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
public class TestSumDocFreq : LuceneTestCase
{
    public virtual void TestSumDocFreq()
    {
        int numDocs = AtLeast(500);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field id = NewStringField("id", "", Field.Store.NO);
        Org.Apache.Lucene.Document.Field field1 = NewTextField("foo", "", Field.Store.NO);
        Org.Apache.Lucene.Document.Field field2 = NewTextField("bar", "", Field.Store.NO);
        doc.Add(id);
        doc.Add(field1);
        doc.Add(field2);
        for (int i = 0; i < numDocs; i++)
        {
            id.SetStringValue("" + i);
            char ch1 = (char)(TestUtil.NextInt(Random(), 'a', 'z'));
            char ch2 = (char)(TestUtil.NextInt(Random(), 'a', 'z'));
            field1.SetStringValue("" + ch1 + " " + ch2);
            ch1 = (char)(TestUtil.NextInt(Random(), 'a', 'z'));
            ch2 = (char)(TestUtil.NextInt(Random(), 'a', 'z'));
            field2.SetStringValue("" + ch1 + " " + ch2);
            writer.AddDocument(doc);
        }

        IndexReader ir = writer.GetReader();
        AssertSumDocFreq(ir);
        ir.Dispose();
        int numDeletions = AtLeast(20);
        for (int i = 0; i < numDeletions; i++)
        {
            writer.DeleteDocuments(new Term("id", "" + Random().NextInt(numDocs)));
        }

        writer.ForceMerge(1);
        writer.Dispose();
        ir = DirectoryReader.Open(dir);
        AssertSumDocFreq(ir);
        ir.Dispose();
        dir.Dispose();
    }

    private void AssertSumDocFreq(IndexReader ir)
    {
        // compute sumDocFreq across all fields
        Collection<string> fields = FieldInfos.GetIndexedFields(ir);
        foreach (string f in fields)
        {
            Terms terms = MultiTerms.GetTerms(ir, f);
            long sumDocFreq = terms.GetSumDocFreq();
            if (sumDocFreq == -1)
            {
                if (VERBOSE)
                {
                    System.@out.Println("skipping field: " + f + ", codec does not support sumDocFreq");
                }

                continue;
            }

            long computedSumDocFreq = 0;
            Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
            while (termsEnum.Next() != null)
            {
                computedSumDocFreq += termsEnum.DocFreq();
            }

            AssertEquals(computedSumDocFreq, sumDocFreq);
        }
    }
}