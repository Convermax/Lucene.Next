using Org.Apache.Lucene.Document;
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
public class TestTerms : LuceneTestCase
{
    public virtual void TestTermMinMaxBasic()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field", "a b c cc ddd", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        Terms terms = MultiTerms.GetTerms(r, "field");
        AssertEquals(new BytesRef("a"), terms.GetMin());
        AssertEquals(new BytesRef("ddd"), terms.GetMax());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestTermMinMaxRandom()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        BytesRef minTerm = null;
        BytesRef maxTerm = null;
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            // System.out.println("  doc " + i);
            CannedBinaryTokenStream.BinaryToken[] tokens = new CannedBinaryTokenStream.BinaryToken[AtLeast(10)];
            for (int j = 0; j < tokens.Length; j++)
            {
                byte[] bytes = new byte[TestUtil.NextInt(Random(), 1, 20)];
                Random().NextBytes(bytes);
                BytesRef tokenBytes = new BytesRef(bytes);
                // System.out.println("    token " + tokenBytes);
                if (minTerm == null || tokenBytes.CompareTo(minTerm) < 0)
                {
                    // System.out.println("      ** new min");
                    minTerm = tokenBytes;
                }

                if (maxTerm == null || tokenBytes.CompareTo(maxTerm) > 0)
                {
                    // System.out.println("      ** new max");
                    maxTerm = tokenBytes;
                }

                tokens[j] = new CannedBinaryTokenStream.BinaryToken(tokenBytes);
            }

            Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedBinaryTokenStream(tokens), TextField.TYPE_NOT_STORED);
            doc.Add(field);
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        Terms terms = MultiTerms.GetTerms(r, "field");
        AssertEquals(minTerm, terms.GetMin());
        AssertEquals(maxTerm, terms.GetMax());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}