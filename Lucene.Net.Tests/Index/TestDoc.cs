using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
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
public class TestDoc : LuceneTestCase
{
    private System.IO.DirectoryInfo workDir;
    private System.IO.DirectoryInfo indexDir;
    private LinkedList<System.IO.DirectoryInfo> files;
    /// <summary>
    /// Set the test case. This test case needs a few text files created in the current working
    /// directory.
    /// </summary>
    public override void SetUp()
    {
        base.SetUp();
        if (VERBOSE)
        {
            System.@out.Println("TEST: setUp");
        }

        workDir = CreateTempDir("TestDoc");
        indexDir = CreateTempDir("testIndex");
        Org.Apache.Lucene.Store.Directory directory = NewFSDirectory(indexDir);
        directory.Dispose();
        files = new LinkedList();
        files.Add(CreateOutput("test.txt", "This is the first test file"));
        files.Add(CreateOutput("test2.txt", "This is the second test file"));
    }

    private System.IO.DirectoryInfo CreateOutput(string name, string text)
    {
        Writer fw = null;
        PrintWriter pw = null;
        try
        {
            System.IO.DirectoryInfo path = workDir.Resolve(name);
            Files.DeleteIfExists(path);
            fw = new System.IO.StreamWriter(Files.NewOutputStream(path), StandardCharsets.UTF_8);
            pw = new PrintWriter(fw);
            pw.Println(text);
            return path;
        }
        finally
        {
            if (pw != null)
                pw.Dispose();
            if (fw != null)
                fw.Dispose();
        }
    }

    /// <summary>
    /// This test executes a number of merges and compares the contents of the segments created when
    /// using compound file or not using one.
    /// 
    /// <p>TODO: the original test used to print the segment contents to System.out for visual
    /// validation. To have the same effect, a new method checkSegment(String name, ...) should be
    /// created that would assert various things about the segment.
    /// </summary>
    public virtual void TestIndexAndMerge()
    {
        System.IO.StringWriter sw = new System.IO.StringWriter();
        PrintWriter @out = new PrintWriter(sw, true);
        Org.Apache.Lucene.Store.Directory directory = NewFSDirectory(indexDir);
        if (directory is MockDirectoryWrapper)
        {
            // We create unreferenced files (we don't even write
            // a segments file):
            ((MockDirectoryWrapper)(directory)).SetAssertNoUnrefencedFilesOnClose(false);
        }

        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(-1).SetMergePolicy(NewLogMergePolicy(10)));
        SegmentCommitInfo si1 = IndexDoc(writer, "test.txt");
        PrintSegment(@out, si1);
        SegmentCommitInfo si2 = IndexDoc(writer, "test2.txt");
        PrintSegment(@out, si2);
        writer.Dispose();
        SegmentCommitInfo siMerge = Merge(directory, si1, si2, "_merge", false);
        PrintSegment(@out, siMerge);
        SegmentCommitInfo siMerge2 = Merge(directory, si1, si2, "_merge2", false);
        PrintSegment(@out, siMerge2);
        SegmentCommitInfo siMerge3 = Merge(directory, siMerge, siMerge2, "_merge3", false);
        PrintSegment(@out, siMerge3);
        directory.Dispose();
        @out.Dispose();
        sw.Dispose();
        string multiFileOutput = sw.ToString();
        sw = new System.IO.StringWriter();
        @out = new PrintWriter(sw, true);
        directory = NewFSDirectory(indexDir);
        if (directory is MockDirectoryWrapper)
        {
            // We create unreferenced files (we don't even write
            // a segments file):
            ((MockDirectoryWrapper)(directory)).SetAssertNoUnrefencedFilesOnClose(false);
        }

        writer = new Org.Apache.Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMaxBufferedDocs(-1).SetMergePolicy(NewLogMergePolicy(10)));
        si1 = IndexDoc(writer, "test.txt");
        PrintSegment(@out, si1);
        si2 = IndexDoc(writer, "test2.txt");
        PrintSegment(@out, si2);
        writer.Dispose();
        siMerge = Merge(directory, si1, si2, "_merge", true);
        PrintSegment(@out, siMerge);
        siMerge2 = Merge(directory, si1, si2, "_merge2", true);
        PrintSegment(@out, siMerge2);
        siMerge3 = Merge(directory, siMerge, siMerge2, "_merge3", true);
        PrintSegment(@out, siMerge3);
        directory.Dispose();
        @out.Dispose();
        sw.Dispose();
        string singleFileOutput = sw.ToString();
        AssertEquals(multiFileOutput, singleFileOutput);
    }

    private SegmentCommitInfo IndexDoc(Org.Apache.Lucene.Index.IndexWriter writer, string fileName)
    {
        System.IO.DirectoryInfo path = workDir.Resolve(fileName);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        System.IO.StreamReader @is = new System.IO.StreamReader(Files.NewInputStream(path), StandardCharsets.UTF_8);
        doc.Add(new TextField("contents", @is));
        writer.AddDocument(doc);
        writer.Commit();
        @is.Dispose();
        return writer.NewestSegment();
    }

    private SegmentCommitInfo Merge(Org.Apache.Lucene.Store.Directory dir, SegmentCommitInfo si1, SegmentCommitInfo si2, string merged, bool useCompoundFile)
    {
        Org.Apache.Lucene.Store.IOContext context = NewIOContext(Random(), new Org.Apache.Lucene.Store.IOContext(new MergeInfo(-1, -1, false, -1)));
        SegmentReader r1 = new SegmentReader(si1, Version.LATEST.major, context);
        SegmentReader r2 = new SegmentReader(si2, Version.LATEST.major, context);
        Codec codec = Codec.GetDefault();
        TrackingDirectoryWrapper trackingDir = new TrackingDirectoryWrapper(si1.info.dir);
        Org.Apache.Lucene.Index.SegmentInfo si = new Org.Apache.Lucene.Index.SegmentInfo(si1.info.dir, Version.LATEST, null, merged, -1, false, false, codec, Collections.EmptyMap(), StringHelper.RandomId(), new Dictionary(), null);
        SegmentMerger merger = new SegmentMerger(Arrays.AsList(r1, r2), si, InfoStream.GetDefault(), trackingDir, new FieldInfos.FieldNumbers(null, null), context, new SameThreadExecutorService());
        merger.Merge();
        r1.Dispose();
        r2.Dispose();
        si.SetFiles(new HashSet(trackingDir.GetCreatedFiles()));
        if (useCompoundFile)
        {
            Collection<string> filesToDelete = si.Files();
            codec.CompoundFormat().Write(dir, si, context);
            si.SetUseCompoundFile(true);
            foreach (string name in filesToDelete)
            {
                si1.info.dir.DeleteFile(name);
            }
        }

        return new SegmentCommitInfo(si, 0, 0, -1L, -1L, -1L, StringHelper.RandomId());
    }

    private void PrintSegment(PrintWriter @out, SegmentCommitInfo si)
    {
        SegmentReader reader = new SegmentReader(si, Version.LATEST.major, NewIOContext(Random()));
        StoredFields storedFields = reader.StoredFields();
        for (int i = 0; i < reader.NumDocs(); i++)
        {
            @out.Println(storedFields.Document(i));
        }

        foreach (FieldInfo fieldInfo in reader.GetFieldInfos())
        {
            if (fieldInfo.GetIndexOptions() == IndexOptions.NONE)
            {
                continue;
            }

            Terms terms = reader.Terms(fieldInfo.name);
            AssertNotNull(terms);
            Org.Apache.Lucene.Index.TermsEnum tis = terms.GetEnumerator();
            while (tis.Next() != null)
            {
                @out.Print("  term=" + fieldInfo.name + ":" + tis.Term());
                @out.Println("    DF=" + tis.DocFreq());
                PostingsEnum positions = tis.Postings(null, PostingsEnum.POSITIONS);
                Bits liveDocs = reader.GetLiveDocs();
                while (positions.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    if (liveDocs != null && liveDocs[positions.DocID()] == false)
                    {
                        continue;
                    }

                    @out.Print(" doc=" + positions.DocID());
                    @out.Print(" TF=" + positions.Freq());
                    @out.Print(" pos=");
                    @out.Print(positions.NextPosition());
                    for (int j = 1; j < positions.Freq(); j++)
                    {
                        @out.Print("," + positions.NextPosition());
                    }

                    @out.Println("");
                }
            }
        }

        reader.Dispose();
    }
}