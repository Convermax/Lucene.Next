using System.Text;
using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestDoc : LuceneTestCase
{
    private FileSystemInfo workDir;
    private FileSystemInfo indexDir;
    private IList<FileSystemInfo> files;
    /// <summary>
    /// Set the test case. This test case needs a few text files created in the current working
    /// directory.
    /// </summary>
    public override void SetUp()
    {
        base.SetUp();
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: setUp");
        }

        workDir = CreateTempDir("TestDoc");
        indexDir = CreateTempDir("testIndex");
        Directory directory = NewFSDirectory(indexDir);
        directory.Dispose();
        files = new List<FileSystemInfo>();
        files.Add(CreateOutput("test.txt", "This is the first test file"));
        files.Add(CreateOutput("test2.txt", "This is the second test file"));
    }

    private FileSystemInfo CreateOutput(string name, string text)
    {
        TextWriter fw = null;
        try
        {
            FileSystemInfo path = workDir.Resolve(name);
            Files.DeleteIfExists(path);
            fw = new StreamWriter(Files.NewOutputStream(path), Encoding.UTF8);
            fw.Println(text);
            return path;
        }
        finally
        {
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
        StringWriter sw = new StringWriter();
        TextWriter @out = sw;
        Directory directory = NewFSDirectory(indexDir);
        if (directory is MockDirectoryWrapper)
        {
            // We create unreferenced files (we don't even write
            // a segments file):
            ((MockDirectoryWrapper)directory).SetAssertNoUnrefencedFilesOnClose(false);
        }

        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Create;
        iwc.MaxBufferedDocs = -1;
        iwc.MergePolicy = NewLogMergePolicy(10);
        IndexWriter writer = new IndexWriter(directory, iwc);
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
        sw = new StringWriter();
        @out = sw;
        directory = NewFSDirectory(indexDir);
        if (directory is MockDirectoryWrapper)
        {
            // We create unreferenced files (we don't even write
            // a segments file):
            ((MockDirectoryWrapper)directory).SetAssertNoUnrefencedFilesOnClose(false);
        }

        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc1.OpenMode = OpenMode.Create;
        iwc1.MaxBufferedDocs = -1;
        iwc1.MergePolicy = NewLogMergePolicy(10);
        writer = new IndexWriter(directory, iwc1);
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

    private SegmentCommitInfo IndexDoc(IndexWriter writer, string fileName)
    {
        FileSystemInfo path = workDir.Resolve(fileName);
        Document doc = new Document();
        StreamReader @is = new StreamReader(Files.NewInputStream(path), Encoding.UTF8);
        doc.Add(new TextField("contents", @is));
        writer.AddDocument(doc);
        writer.Commit();
        @is.Dispose();
        return writer.NewestSegment();
    }

    private SegmentCommitInfo Merge(Directory dir, SegmentCommitInfo si1, SegmentCommitInfo si2, string merged, bool useCompoundFile)
    {
        IOContext context = NewIOContext(Random(), IOContext.Merge(new MergeInfo(-1, -1, false, -1)));
        SegmentReader r1 = new SegmentReader(si1, Version.Latest.Major, context);
        SegmentReader r2 = new SegmentReader(si2, Version.Latest.Major, context);
        Codec codec = Codec.Default;
        TrackingDirectoryWrapper trackingDir = new TrackingDirectoryWrapper(si1.Info.Dir);
        SegmentInfo si = new SegmentInfo(si1.Info.Dir, Version.Latest, null, merged, -1, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), new Dictionary<string, string>(), null);
        SegmentMerger merger = new SegmentMerger(Arrays.AsList(r1, r2), si, InfoStream.Default, trackingDir, new FieldInfos.FieldNumbers(null, null), context, SameThreadTaskScheduler.Instance, null);
        merger.Merge();
        merger.CleanupMerge();
        r1.Dispose();
        r2.Dispose();
        si.SetFiles(new HashSet<string>(trackingDir.GetCreatedFiles()));
        if (useCompoundFile)
        {
            ICollection<string> filesToDelete = si.GetFiles();
            codec.CompoundFormat.Write(dir, si, context);
            si.UseCompoundFile = true;
            foreach (string name in filesToDelete)
            {
                si1.Info.Dir.DeleteFile(name);
            }
        }

        return new SegmentCommitInfo(si, 0, 0, -1L, -1L, -1L, StringHelper.RandomId());
    }

    private void PrintSegment(TextWriter @out, SegmentCommitInfo si)
    {
        SegmentReader reader = new SegmentReader(si, Version.Latest.Major, NewIOContext(Random()));
        StoredFields storedFields = reader.GetStoredFields();
        for (int i = 0; i < reader.NumDocs; i++)
        {
            @out.Println(storedFields.GetDocument(i));
        }

        foreach (FieldInfo fieldInfo in reader.FieldInfos)
        {
            if (fieldInfo.IndexOptions == IndexOptions.None)
            {
                continue;
            }

            Terms terms = reader.GetTerms(fieldInfo.Name);
            AssertNotNull(terms);
            TermsEnum tis = terms.GetIterator();
            while (tis.Next() != null)
            {
                @out.Print("  term=" + fieldInfo.Name + ":" + tis.Term);
                @out.Println("    DF=" + tis.DocFreq);
                PostingsEnum positions = tis.GetPostings(null, PostingsEnum.Positions);
                IBits liveDocs = reader.LiveDocs;
                while (positions.NextDoc() != DocIdSetIterator.NoMoreDocs)
                {
                    if (liveDocs != null && liveDocs[positions.DocID] == false)
                    {
                        continue;
                    }

                    @out.Print(" doc=" + positions.DocID);
                    @out.Print(" TF=" + positions.Freq);
                    @out.Print(" pos=");
                    @out.Print(positions.NextPosition());
                    for (int j = 1; j < positions.Freq; j++)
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
