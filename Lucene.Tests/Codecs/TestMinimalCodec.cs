using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene.Codecs;

public class TestMinimalCodec : LuceneTestCase
{
    public virtual void DoTestMinimalCodec()
    {
        RunMinimalCodecTest(false);
    }

    public virtual void TestMinimalCompoundCodec()
    {
        RunMinimalCodecTest(true);
    }

    private void RunMinimalCodecTest(bool useCompoundFile)
    {
        using (BaseDirectoryWrapper dir = NewDirectory())
        {
            IndexWriterConfig writerConfig = NewIndexWriterConfig(new MockAnalyzer(Random()));
            writerConfig.Codec = useCompoundFile ? new MinimalCompoundCodec() : new MinimalCodec();
            writerConfig.UseCompoundFile = useCompoundFile;
            if (!useCompoundFile)
            {
                // Avoid using MockMP as it randomly enables compound file creation
                writerConfig.MergePolicy = NewMergePolicy(Random(), false);
                writerConfig.Codec.CompoundFormat.ShouldUseCompoundFile = false;
                writerConfig.Codec.CompoundFormat.MaxCFSSegmentSizeMB = double.PositiveInfinity;
            }

            using (IndexWriter writer = new IndexWriter(dir, writerConfig))
            {
                writer.AddDocument(BasicDocument());
                writer.Flush();
                // create second segment
                writer.AddDocument(BasicDocument());
                // test merges
                writer.ForceMerge(1);
                if (RandomBoolean())
                {
                    writer.Commit();
                }

                using (DirectoryReader reader = DirectoryReader.Open(writer))
                {
                    AssertEquals(2, reader.NumDocs);
                }
            }
        }
    }

    /// <summary>
    /// returns a basic document with no indexed fields
    /// </summary>
    private static Document BasicDocument()
    {
        return new Document();
    }

    /// <summary>
    /// Minimal codec implementation for working with the most basic documents
    /// </summary>
    public class MinimalCodec : Codec
    {
        protected readonly Codec wrappedCodec = TestUtil.GetDefaultCodec();
        public MinimalCodec() : this("MinimalCodec")
        {
        }

        protected MinimalCodec(string name) : base(name)
        {
        }

        public override FieldInfosFormat FieldInfosFormat => wrappedCodec.FieldInfosFormat;

        public override SegmentInfoFormat SegmentInfoFormat => wrappedCodec.SegmentInfoFormat;

        public override CompoundFormat CompoundFormat => wrappedCodec.CompoundFormat;

        public override LiveDocsFormat LiveDocsFormat
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override StoredFieldsFormat StoredFieldsFormat
        {
            get
            {
                // TODO: avoid calling this when no stored fields are written or read
                return wrappedCodec.StoredFieldsFormat;
            }
        }

        public override PostingsFormat PostingsFormat
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override DocValuesFormat DocValuesFormat
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override TermVectorsFormat TermVectorsFormat
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override NormsFormat NormsFormat
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override PointsFormat PointsFormat
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override KnnVectorsFormat KnnVectorsFormat
        {
            get
            {
                throw new NotSupportedException();
            }
        }
    }

    /// <summary>
    /// Minimal codec implementation for working with the most basic documents, supporting compound
    /// formats
    /// </summary>
    public class MinimalCompoundCodec : MinimalCodec
    {
        public MinimalCompoundCodec() : base("MinimalCompoundCodec")
        {
        }

        public override CompoundFormat CompoundFormat => wrappedCodec.CompoundFormat;
    }
}
