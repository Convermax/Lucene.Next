using Lucene.Document;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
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
            Lucene.Index.IndexWriterConfig writerConfig = NewIndexWriterConfig(new MockAnalyzer(Random())).SetCodec(useCompoundFile ? new MinimalCompoundCodec() : new MinimalCodec()).SetUseCompoundFile(useCompoundFile);
            if (!useCompoundFile)
            {
                // Avoid using MockMP as it randomly enables compound file creation
                writerConfig.SetMergePolicy(NewMergePolicy(Random(), false));
                writerConfig.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
                writerConfig.GetCodec().CompoundFormat().SetMaxCFSSegmentSizeMB(double.PositiveInfinity);
            }

            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, writerConfig))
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

                using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
                {
                    AssertEquals(2, reader.NumDocs());
                }
            }
        }
    }

    /// <summary>
    /// returns a basic document with no indexed fields
    /// </summary>
    private static Lucene.Document.Document BasicDocument()
    {
        return new Lucene.Document.Document();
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

        public override FieldInfosFormat FieldInfosFormat()
        {
            return wrappedCodec.FieldInfosFormat();
        }

        public override SegmentInfoFormat SegmentInfoFormat()
        {
            return wrappedCodec.SegmentInfoFormat();
        }

        public override CompoundFormat CompoundFormat()
        {
            return wrappedCodec.CompoundFormat();
        }

        public override LiveDocsFormat LiveDocsFormat()
        {
            throw new NotSupportedException();
        }

        public override StoredFieldsFormat StoredFieldsFormat()
        {
            // TODO: avoid calling this when no stored fields are written or read
            return wrappedCodec.StoredFieldsFormat();
        }

        public override PostingsFormat PostingsFormat()
        {
            throw new NotSupportedException();
        }

        public override DocValuesFormat DocValuesFormat()
        {
            throw new NotSupportedException();
        }

        public override TermVectorsFormat TermVectorsFormat()
        {
            throw new NotSupportedException();
        }

        public override NormsFormat NormsFormat()
        {
            throw new NotSupportedException();
        }

        public override PointsFormat PointsFormat()
        {
            throw new NotSupportedException();
        }

        public override KnnVectorsFormat KnnVectorsFormat()
        {
            throw new NotSupportedException();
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

        public override CompoundFormat CompoundFormat()
        {
            return wrappedCodec.CompoundFormat();
        }
    }
}