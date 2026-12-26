using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene.Index;

[SuppressCodecs("SimpleText", "Direct", "Compressing")]
[TimeoutSuite(millis: 4 * TimeUnits.Hour)]
public class Test2BPostings : LuceneTestCase
{
    [Nightly]
    public virtual void Test()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BPostings"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)dir).SetThrottling(MockDirectoryWrapper.Throttling.Never);
        }

        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()))
        {
            MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush,
            RAMBufferSizeMB = 256.0,
            MergeScheduler = new ConcurrentMergeScheduler(),
            MergePolicy = NewLogMergePolicy(10),
            OpenMode = OpenMode.Create
        };
        iwc.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        IndexWriter w = new IndexWriter(dir, iwc);
        MergePolicy mp = w.Config.MergePolicy;
        if (mp is LogByteSizeMergePolicy)
        {
            // 1 petabyte:
            ((LogByteSizeMergePolicy)mp).MaxMergeMB = 1024 * 1024 * 1024;
        }

        Document doc = new Document();
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.OmitNorms = true;
        ft.IndexOptions = IndexOptions.Docs;
        Field field = new Field("field", new MyTokenStream(), ft);
        doc.Add(field);
        int numDocs = (int.MaxValue / 26) + 1;
        for (int i = 0; i < numDocs; i++)
        {
            w.AddDocument(doc);
            if (Verbose && i % 100000 == 0)
            {
                JavaSystem.Out.Println(i + " of " + numDocs + "...");
            }
        }

        w.ForceMerge(1);
        w.Dispose();
        dir.Dispose();
    }

    public sealed class MyTokenStream : TokenStream
    {
        private readonly ICharTermAttribute termAtt;
        internal int index;

        public MyTokenStream()
        {
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        }

        public override bool IncrementToken()
        {
            if (index <= 'z')
            {
                ClearAttributes();
                termAtt.SetLength(1);
                termAtt.Buffer[0] = (char)index++;
                return true;
            }

            return false;
        }

        public override void Reset()
        {
            index = 'a';
        }
    }
}
