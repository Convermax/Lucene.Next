using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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

namespace Lucene.Index;
public class TestCrashCausesCorruptIndex : LuceneTestCase
{
    internal System.IO.DirectoryInfo path;
    /// <summary>
    /// LUCENE-3627: This test fails.
    /// </summary>
    public virtual void TestCrashCorruptsIndexing()
    {
        path = CreateTempDir("testCrashCorruptsIndexing");
        IndexAndCrashOnCreateOutputSegments2();
        SearchForFleas(2);
        IndexAfterRestart();
        SearchForFleas(3);
    }

    /// <summary>
    /// index 1 document and commit. prepare for crashing. index 1 more document, and upon commit,
    /// creation of segments_2 will crash.
    /// </summary>
    private void IndexAndCrashOnCreateOutputSegments2()
    {
        Lucene.Store.Directory realDirectory = FSDirectory.Open(path);
        CrashAfterCreateOutput crashAfterCreateOutput = new CrashAfterCreateOutput(realDirectory);
        // NOTE: cannot use RandomIndexWriter because it
        // sometimes commits:
        Lucene.Index.IndexWriter indexWriter = new Lucene.Index.IndexWriter(crashAfterCreateOutput, NewIndexWriterConfig(new MockAnalyzer(Random())));
        indexWriter.AddDocument(GetDocument());
        // writes segments_1:
        indexWriter.Commit();
        crashAfterCreateOutput.SetCrashAfterCreateOutput("pending_segments_2");
        indexWriter.AddDocument(GetDocument());
        // tries to write segments_2 but hits fake exc:
        ExpectThrows<CrashingException>(typeof(CrashingException), (() =>
        {
            indexWriter.Commit();
        }));
        // writes segments_3
        indexWriter.Dispose();
        AssertFalse(SlowFileExists(realDirectory, "segments_2"));
        crashAfterCreateOutput.Dispose();
    }

    /// <summary>
    /// Attempts to index another 1 document.
    /// </summary>
    private void IndexAfterRestart()
    {
        Lucene.Store.Directory realDirectory = NewFSDirectory(path);
        // LUCENE-3627 (before the fix): this line fails because
        // it doesn't know what to do with the created but empty
        // segments_2 file
        Lucene.Index.IndexWriter indexWriter = new Lucene.Index.IndexWriter(realDirectory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // currently the test fails above.
        // however, to test the fix, the following lines should pass as well.
        indexWriter.AddDocument(GetDocument());
        indexWriter.Dispose();
        AssertFalse(SlowFileExists(realDirectory, "segments_2"));
        realDirectory.Dispose();
    }

    /// <summary>
    /// Run an example search.
    /// </summary>
    private void SearchForFleas(int expectedTotalHits)
    {
        Lucene.Store.Directory realDirectory = NewFSDirectory(path);
        IndexReader indexReader = DirectoryReader.Open(realDirectory);
        IndexSearcher indexSearcher = NewSearcher(indexReader);
        TopDocs topDocs = indexSearcher.Search(new TermQuery(new Term(TEXT_FIELD, "fleas")), 10);
        AssertNotNull(topDocs);
        AssertEquals(expectedTotalHits, topDocs.totalHits.Value());
        indexReader.Dispose();
        realDirectory.Dispose();
    }

    private static readonly string TEXT_FIELD = "text";
    /// <summary>
    /// Gets a document with content "my dog has fleas".
    /// </summary>
    private Lucene.Document.Document GetDocument()
    {
        Lucene.Document.Document document = new Lucene.Document.Document();
        document.Add(NewTextField(TEXT_FIELD, "my dog has fleas", Field.Store.NO));
        return document;
    }

    /// <summary>
    /// The marker RuntimeException that we use in lieu of an actual machine crash.
    /// </summary>
    private class CrashingException : Exception
    {
        public CrashingException(string msg) : base(msg)
        {
        }
    }

    /// <summary>
    /// This test class provides direct access to "simulating" a crash right after
    /// realDirectory.createOutput(..) has been called on a certain specified name.
    /// </summary>
    private class CrashAfterCreateOutput : FilterDirectory
    {
        private string crashAfterCreateOutput;
        public CrashAfterCreateOutput(Lucene.Store.Directory realDirectory) : base(realDirectory)
        {
        }

        public virtual void SetCrashAfterCreateOutput(string name)
        {
            this.crashAfterCreateOutput = name;
        }

        public override Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext cxt)
        {
            Lucene.Store.IndexOutput indexOutput = @in.CreateOutput(name, cxt);
            if (null != crashAfterCreateOutput && name.Equals(crashAfterCreateOutput))
            {
                // CRASH!
                indexOutput.Dispose();
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: now crash");
                    new Exception().PrintStackTrace(DummySystem.@out);
                }

                throw new CrashingException("crashAfterCreateOutput " + crashAfterCreateOutput);
            }

            return indexOutput;
        }
    }
}