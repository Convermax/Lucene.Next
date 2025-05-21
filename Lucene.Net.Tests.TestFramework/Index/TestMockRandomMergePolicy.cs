using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Tests.Index;
public class TestMockRandomMergePolicy : LuceneTestCase
{
    public virtual void TestReverseWithParents()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetParentField("_parent"));
        IList<Org.Apache.Lucene.Document.Document> docs = new List();
        for (int i = 0; i < 5; ++i)
        {
            docs.Add(new Org.Apache.Lucene.Document.Document());
        }

        w.AddDocuments(docs.SubList(0, 2));
        w.AddDocuments(docs.SubList(0, 4));
        w.AddDocuments(docs.SubList(0, 3));
        w.ForceMerge(1);
        w.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        CodecReader codecReader = (CodecReader)(GetOnlyLeafReader(reader));
        Org.Apache.Lucene.Index.Sorter.DocMap docMap = MockRandomMergePolicy.Reverse(codecReader);
        AssertEquals(7, docMap.OldToNew(0));
        AssertEquals(8, docMap.OldToNew(1));
        AssertEquals(3, docMap.OldToNew(2));
        AssertEquals(4, docMap.OldToNew(3));
        AssertEquals(5, docMap.OldToNew(4));
        AssertEquals(6, docMap.OldToNew(5));
        AssertEquals(0, docMap.OldToNew(6));
        AssertEquals(1, docMap.OldToNew(7));
        AssertEquals(2, docMap.OldToNew(8));
        AssertEquals(6, docMap.NewToOld(0));
        AssertEquals(7, docMap.NewToOld(1));
        AssertEquals(8, docMap.NewToOld(2));
        AssertEquals(2, docMap.NewToOld(3));
        AssertEquals(3, docMap.NewToOld(4));
        AssertEquals(4, docMap.NewToOld(5));
        AssertEquals(5, docMap.NewToOld(6));
        AssertEquals(0, docMap.NewToOld(7));
        AssertEquals(1, docMap.NewToOld(8));
        reader.Dispose();
        dir.Dispose();
    }
}