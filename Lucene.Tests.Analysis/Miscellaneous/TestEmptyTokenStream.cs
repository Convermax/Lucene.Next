using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Miscellaneous;
public class TestEmptyTokenStream : BaseTokenStreamTestCase
{
    public virtual void TestConsume()
    {
        TokenStream ts = new EmptyTokenStream();
        ts.Reset();
        AssertFalse(ts.IncrementToken());
        ts.End();
        ts.Dispose();
        // try again with reuse:
        ts.Reset();
        AssertFalse(ts.IncrementToken());
        ts.End();
        ts.Dispose();
    }

    public virtual void TestConsume2()
    {
        BaseTokenStreamTestCase.AssertTokenStreamContents(new EmptyTokenStream(), new string[0]);
    }

    public virtual void TestIndexWriter_LUCENE4656()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(null));
        TokenStream ts = new EmptyTokenStream();
        AssertFalse(ts.HasAttribute(typeof(TermToBytesRefAttribute)));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.YES));
        doc.Add(new TextField("description", ts));
        // this should not fail because we have no TermToBytesRefAttribute
        writer.AddDocument(doc);
        AssertEquals(1, writer.GetDocStats().numDocs);
        writer.Dispose();
        directory.Dispose();
    }
}