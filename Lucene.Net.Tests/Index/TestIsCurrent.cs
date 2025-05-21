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
public class TestIsCurrent : LuceneTestCase
{
    private RandomIndexWriter writer;
    private Org.Apache.Lucene.Store.Directory directory;
    public override void SetUp()
    {
        base.SetUp();
        // initialize directory
        directory = NewDirectory();
        writer = new RandomIndexWriter(Random(), directory);
        // write document
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("UUID", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
    }

    public override void TearDown()
    {
        base.TearDown();
        writer.Dispose();
        directory.Dispose();
    }

    /// <summary>
    /// Failing testcase showing the trouble
    /// </summary>
    public virtual void TestDeleteByTermIsCurrent()
    {
        // get reader
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader();
        // assert index has a document and reader is up2date
        AssertEquals("One document should be in the index", 1, writer.GetDocStats().numDocs);
        AssertTrue("One document added, reader should be current", reader.IsCurrent());
        // remove document
        Term idTerm = new Term("UUID", "1");
        writer.DeleteDocuments(idTerm);
        writer.Commit();
        // assert document has been deleted (index changed), reader is stale
        AssertEquals("Document should be removed", 0, writer.GetDocStats().numDocs);
        AssertFalse("Reader should be stale", reader.IsCurrent());
        reader.Dispose();
    }

    /// <summary>
    /// Testcase for example to show that writer.deleteAll() is working as expected
    /// </summary>
    public virtual void TestDeleteAllIsCurrent()
    {
        // get reader
        Org.Apache.Lucene.Index.DirectoryReader reader = writer.GetReader();
        // assert index has a document and reader is up2date
        AssertEquals("One document should be in the index", 1, writer.GetDocStats().numDocs);
        AssertTrue("Document added, reader should be stale ", reader.IsCurrent());
        // remove all documents
        writer.DeleteAll();
        writer.Commit();
        // assert document has been deleted (index changed), reader is stale
        AssertEquals("Document should be removed", 0, writer.GetDocStats().numDocs);
        AssertFalse("Reader should be stale", reader.IsCurrent());
        reader.Dispose();
    }
}