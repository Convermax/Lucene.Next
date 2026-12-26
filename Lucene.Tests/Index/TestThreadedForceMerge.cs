using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestThreadedForceMerge : LuceneTestCase
{
    private static Analyzer analyzer;
    private static readonly int NumThreads = 3;
    private static readonly int NumIter = 1;
    private static readonly int NumIter2 = 1;
    private volatile bool failed;
    public TestThreadedForceMerge()
    {
        analyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true);
    }

    private void SetFailed()
    {
        failed = true;
    }

    public virtual void RunTest(Random random, Directory directory)
    {
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.OpenMode = OpenMode.Create;
        iwc.MaxBufferedDocs = 2;
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter writer = new IndexWriter(directory, iwc);
        for (int iter = 0; iter < NumIter; iter++)
        {
            int iterFinal = iter;
            ((LogMergePolicy)writer.Config.MergePolicy).MergeFactor = 1000;
            FieldType customType = new FieldType(StringField.TypeStored);
            customType.OmitNorms = true;
            for (int i = 0; i < 200; i++)
            {
                Document d = new Document();
                d.Add(NewField("id", Convert.ToString(i), customType));
                d.Add(NewField("contents", English.IntToEnglish(i), customType));
                writer.AddDocument(d);
            }

            ((LogMergePolicy)writer.Config.MergePolicy).MergeFactor = 4;
            ThreadWrapper[] threads = new ThreadWrapper[NumThreads];
            for (int i = 0; i < NumThreads; i++)
            {
                int iFinal = i;
                IndexWriter writerFinal = writer;
                threads[i] = new AnonymousThreadWrapper(this, writerFinal, iFinal, iterFinal, customType);
            }

            for (int i = 0; i < NumThreads; i++)
                threads[i].Start();
            for (int i = 0; i < NumThreads; i++)
                threads[i].Join();
            AssertTrue(!failed);
            int expectedDocCount = (int)((1 + iter) * (200 + 8 * NumIter2 * (NumThreads / 2.0) * (1 + NumThreads)));
            AssertEquals("index=" + writer.SegString() + " numDocs=" + writer.GetDocStats().NumDocs + " maxDoc=" + writer.GetDocStats().MaxDoc + " config=" + writer.Config, expectedDocCount, writer.GetDocStats().NumDocs);
            AssertEquals("index=" + writer.SegString() + " numDocs=" + writer.GetDocStats().NumDocs + " maxDoc=" + writer.GetDocStats().MaxDoc + " config=" + writer.Config, expectedDocCount, writer.GetDocStats().MaxDoc);
            writer.Dispose();
            IndexWriterConfig iwc1 = NewIndexWriterConfig(analyzer);
            iwc1.OpenMode = OpenMode.Append;
            iwc1.MaxBufferedDocs = 2;
            writer = new IndexWriter(directory, iwc1);
            DirectoryReader reader = DirectoryReader.Open(directory);
            AssertEquals("reader=" + reader, 1, reader.Leaves.Count);
            AssertEquals(expectedDocCount, reader.NumDocs);
            reader.Dispose();
        }

        writer.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                for (int j = 0; j < NumIter2; j++)
                {
                    writerFinal.ForceMerge(1, false);
                    for (int k = 0; k < 17 * (1 + iFinal); k++)
                    {
                        Document d = new Document();
                        d.Add(NewField("id", iterFinal + "_" + iFinal + "_" + j + "_" + k, customType));
                        d.Add(NewField("contents", English.IntToEnglish(iFinal + k), customType));
                        writerFinal.AddDocument(d);
                    }

                    for (int k = 0; k < 9 * (1 + iFinal); k++)
                        writerFinal.DeleteDocuments(new Term("id", iterFinal + "_" + iFinal + "_" + j + "_" + k));
                    writerFinal.ForceMerge(1);
                }
            }
            catch (Exception t)
            {
                this.pclass.SetFailed();
                JavaSystem.Out.Println(Thread.CurrentThread.GetName() + ": hit exception");
                t.PrintStackTrace(JavaSystem.Out);
            }
        }

        private readonly TestThreadedForceMerge pclass;
        private readonly IndexWriter writerFinal;
        private readonly int iFinal;
        private readonly int iterFinal;
        private readonly FieldType customType;
        public AnonymousThreadWrapper(TestThreadedForceMerge pclass, IndexWriter writerFinal, int iFinal, int iterFinal, FieldType customType)
        {
            this.pclass = pclass;
            this.writerFinal = writerFinal;
            this.iFinal = iFinal;
            this.iterFinal = iterFinal;
            this.customType = customType;
        }
    }

    public virtual void DoTestThreadedForceMerge()
    {
        Directory directory = NewDirectory();
        RunTest(Random(), directory);
        directory.Dispose();
    }
}
