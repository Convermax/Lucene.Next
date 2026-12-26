using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene.Index;

[SuppressCodecs("SimpleText", "Direct")]
[Monster("uses lots of space and takes a few minutes")]
public class Test2BPositions : LuceneTestCase
{
    public Test2BPositions(ITestOutputHelper output) : base(output)
    {
    }

    public virtual void Test()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BPositions"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)dir).SetThrottling(MockDirectoryWrapper.Throttling.Never);
        }

        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))
        {
            MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush,
            RAMBufferSizeMB = 256.0,
            MergeScheduler = new ConcurrentMergeScheduler(),
            MergePolicy = NewLogMergePolicy(10),
            OpenMode = OpenMode.Create,
            Codec = TestUtil.GetDefaultCodec()
        });
        w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        MergePolicy mp = w.Config.MergePolicy;
        if (mp is LogByteSizeMergePolicy)
        {
            // 1 petabyte:
            ((LogByteSizeMergePolicy)mp).MaxMergeMB = 1024 * 1024 * 1024;
        }

        Document doc = new Document();
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.OmitNorms = true;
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
        private readonly IPositionIncrementAttribute posIncAtt;
        internal int index;

        public MyTokenStream()
        {
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        }

        public override bool IncrementToken()
        {
            if (index < 52)
            {
                ClearAttributes();
                termAtt.SetLength(1);
                termAtt.Buffer[0] = 'a';
                posIncAtt.PositionIncrement = 1 + index;
                index++;
                return true;
            }

            return false;
        }

        public override void Reset()
        {
            index = 0;
        }
    }
}
