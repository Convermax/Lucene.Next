using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestParallelReaderEmptyIndex : LuceneTestCase
{
    /// <summary>
    /// Creates two empty indexes and wraps a ParallelReader around. Adding this reader to a new index
    /// should not throw any exception.
    /// </summary>
    public virtual void TestEmptyIndex()
    {
        Org.Apache.Lucene.Store.Directory rd1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(rd1, NewIndexWriterConfig(new MockAnalyzer(Random())));
        iw.Dispose();
        // create a copy:
        Org.Apache.Lucene.Store.Directory rd2 = NewDirectory(rd1);
        Org.Apache.Lucene.Store.Directory rdOut = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iwOut = new Org.Apache.Lucene.Index.IndexWriter(rdOut, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // add a readerless parallel reader
        iwOut.AddIndexes(SlowCodecReaderWrapper.Wrap(new ParallelLeafReader()));
        iwOut.ForceMerge(1);
        ParallelCompositeReader cpr = new ParallelCompositeReader(DirectoryReader.Open(rd1), DirectoryReader.Open(rd2));
        // When unpatched, Lucene crashes here with a NoSuchElementException (caused by
        // ParallelTermEnum)
        IList<CodecReader> leaves = new List();
        foreach (LeafReaderContext leaf in cpr.Leaves())
        {
            leaves.Add(SlowCodecReaderWrapper.Wrap(leaf.Reader()));
        }

        iwOut.AddIndexes(leaves.ToArray(new CodecReader[0]));
        iwOut.ForceMerge(1);
        iwOut.Dispose();
        rdOut.Dispose();
        rd1.Dispose();
        rd2.Dispose();
    }

    /// <summary>
    /// This method creates an empty index (numFields=0, numDocs=0) but is marked to have TermVectors.
    /// Adding this index to another index should not throw any exception.
    /// </summary>
    public virtual void TestEmptyIndexWithVectors()
    {
        Org.Apache.Lucene.Store.Directory rd1 = NewDirectory();
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: make 1st writer");
            }

            Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(rd1, NewIndexWriterConfig(new MockAnalyzer(Random())));
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            Org.Apache.Lucene.Document.Field idField = NewTextField("id", "", Field.Store.NO);
            doc.Add(idField);
            FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
            customType.SetStoreTermVectors(true);
            doc.Add(NewField("test", "", customType));
            idField.SetStringValue("1");
            iw.AddDocument(doc);
            doc.Add(NewField("test", "", customType));
            idField.SetStringValue("2");
            iw.AddDocument(doc);
            iw.Dispose();
            Org.Apache.Lucene.Index.IndexWriterConfig dontMergeConfig = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE);
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: make 2nd writer");
            }

            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(rd1, dontMergeConfig);
            writer.DeleteDocuments(new Term("id", "1"));
            writer.Dispose();
            IndexReader ir = DirectoryReader.Open(rd1);
            AssertEquals(2, ir.MaxDoc());
            AssertEquals(1, ir.NumDocs());
            ir.Dispose();
            iw = new Org.Apache.Lucene.Index.IndexWriter(rd1, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
            iw.ForceMerge(1);
            iw.Dispose();
        }

        Org.Apache.Lucene.Store.Directory rd2 = NewDirectory();
        {
            Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(rd2, NewIndexWriterConfig(new MockAnalyzer(Random())));
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            iw.AddDocument(doc);
            iw.Dispose();
        }

        Org.Apache.Lucene.Store.Directory rdOut = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iwOut = new Org.Apache.Lucene.Index.IndexWriter(rdOut, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Index.DirectoryReader reader1 = DirectoryReader.Open(rd1);
        Org.Apache.Lucene.Index.DirectoryReader reader2 = DirectoryReader.Open(rd2);
        ParallelLeafReader pr = new ParallelLeafReader(false, GetOnlyLeafReader(reader1), GetOnlyLeafReader(reader2));
        // When unpatched, Lucene crashes here with an ArrayIndexOutOfBoundsException (caused by
        // TermVectorsWriter)
        iwOut.AddIndexes(SlowCodecReaderWrapper.Wrap(pr));
        pr.Dispose();
        reader1.Dispose();
        reader2.Dispose();
        // assert subreaders were closed
        AssertEquals(0, reader1.GetRefCount());
        AssertEquals(0, reader2.GetRefCount());
        rd1.Dispose();
        rd2.Dispose();
        iwOut.ForceMerge(1);
        iwOut.Dispose();
        rdOut.Dispose();
    }
}