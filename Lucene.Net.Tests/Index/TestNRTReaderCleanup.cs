using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Tests.Util.LuceneTestCase;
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
[SuppressFileSystems("WindowsFS")]
public class TestNRTReaderCleanup : LuceneTestCase
{
    public virtual void TestClosingNRTReaderDoesNotCorruptYourIndex()
    {
        // Windows disallows deleting & overwriting files still
        // open for reading:
        AssumeFalse("this test can't run on Windows", Constants.WINDOWS);
        MockDirectoryWrapper dir = NewMockDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        LogMergePolicy lmp = new LogDocMergePolicy();
        lmp.SetMergeFactor(2);
        iwc.SetMergePolicy(lmp);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("a", "foo", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        w.AddDocument(doc);
        // Get a new reader, but this also sets off a merge:
        IndexReader r = w.GetReader();
        w.Dispose();
        // Blow away index and make a new writer:
        foreach (string name in dir.ListAll())
        {
            dir.DeleteFile(name);
        }

        w = new RandomIndexWriter(Random(), dir);
        w.AddDocument(doc);
        w.Dispose();
        r.Dispose();
        dir.Dispose();
    }
}