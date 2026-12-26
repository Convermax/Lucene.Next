using System.Text.RegularExpressions;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Codecs.Compressing;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene.Index;

[SuppressCodecs("SimpleText", "Direct")]
[Monster("takes ~20GB-30GB of space and 10 minutes")]
public class Test2BPostingsBytes : LuceneTestCase
{
    public virtual void Test()
    {
        IndexWriterConfig defaultConfig = new IndexWriterConfig(null);
        Codec defaultCodec = defaultConfig.Codec;
        if (new IndexWriterConfig(null).Codec is CompressingCodec)
        {
            Regex regex = new Regex("maxDocsPerChunk=(\\d+), blockSize=(\\d+)", RegexOptions.Compiled);
            Matcher matcher = regex.Matcher(defaultCodec.ToString());
            AssertTrue("Unexpected CompressingCodec toString() output: " + defaultCodec.ToString(), matcher.Find());
            int maxDocsPerChunk = int.Parse(matcher.Group(1));
            int blockSize = int.Parse(matcher.Group(2));
            int product = maxDocsPerChunk * blockSize;
            AssumeTrue(defaultCodec.Name + " maxDocsPerChunk (" + maxDocsPerChunk + ") * blockSize (" + blockSize + ") < 16 - this can trigger OOM with -Ptests.heapsize=30g", product >= 16);
        }

        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BPostingsBytes1"));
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
        ft.IndexOptions = IndexOptions.DocsAndFreqs;
        ft.OmitNorms = true;
        MyTokenStream tokenStream = new MyTokenStream();
        Field field = new Field("field", tokenStream, ft);
        doc.Add(field);
        int numDocs = 1000;
        for (int i = 0; i < numDocs; i++)
        {
            if (i % 2 == 1)
            {
                // trick blockPF's little optimization
                tokenStream.n = 65536;
            }
            else
            {
                tokenStream.n = 65537;
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.Dispose();
        DirectoryReader oneThousand = DirectoryReader.Open(dir);
        DirectoryReader[] subReaders = new DirectoryReader[1000];
        Arrays.Fill(subReaders, oneThousand);
        BaseDirectoryWrapper dir2 = NewFSDirectory(CreateTempDir("2BPostingsBytes2"));
        if (dir2 is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)dir2).SetThrottling(MockDirectoryWrapper.Throttling.Never);
        }

        IndexWriter w2 = new IndexWriter(dir2, new IndexWriterConfig(null));
        TestUtil.AddIndexesSlowly(w2, subReaders);
        w2.ForceMerge(1);
        w2.Dispose();
        oneThousand.Dispose();
        DirectoryReader oneMillion = DirectoryReader.Open(dir2);
        subReaders = new DirectoryReader[2000];
        Arrays.Fill(subReaders, oneMillion);
        BaseDirectoryWrapper dir3 = NewFSDirectory(CreateTempDir("2BPostingsBytes3"));
        if (dir3 is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)dir3).SetThrottling(MockDirectoryWrapper.Throttling.Never);
        }

        IndexWriter w3 = new IndexWriter(dir3, new IndexWriterConfig(null));
        TestUtil.AddIndexesSlowly(w3, subReaders);
        w3.ForceMerge(1);
        w3.Dispose();
        oneMillion.Dispose();
        dir.Dispose();
        dir2.Dispose();
        dir3.Dispose();
    }

    public sealed class MyTokenStream : TokenStream
    {
        private readonly ICharTermAttribute termAtt;
        internal int index;
        internal int n;

        public MyTokenStream()
        {
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        }

        public override bool IncrementToken()
        {
            if (index < n)
            {
                ClearAttributes();
                termAtt.Buffer[0] = 'a';
                termAtt.SetLength(1);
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
