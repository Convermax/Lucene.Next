using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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
public class TestAllFilesHaveCodecHeader : LuceneTestCase
{
    public virtual void Test()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetCodec(TestUtil.GetDefaultCodec());
        RandomIndexWriter riw = new RandomIndexWriter(Random(), dir, conf);
        // Use LineFileDocs so we (hopefully) get most Lucene features
        // tested, e.g. IntPoint was recently added to it:
        LineFileDocs docs = new LineFileDocs(Random());
        for (int i = 0; i < 100; i++)
        {
            riw.AddDocument(docs.NextDoc());
            if (Random().NextInt(7) == 0)
            {
                riw.Commit();
            }

            if (Random().NextInt(20) == 0)
            {
                riw.DeleteDocuments(new Term("docid", Convert.ToString(i)));
            }

            if (Random().NextInt(15) == 0)
            {
                riw.UpdateNumericDocValue(new Term("docid", Convert.ToString(i)), "page_views", Long.ValueOf(i));
            }
        }

        riw.Dispose();
        CheckHeaders(dir, new Dictionary<string, string>());
        dir.Dispose();
    }

    private void CheckHeaders(Org.Apache.Lucene.Store.Directory dir, Dictionary<string, string> namesToExtensions)
    {
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        CheckHeader(dir, sis.GetSegmentsFileName(), namesToExtensions, sis.GetId());
        foreach (SegmentCommitInfo si in sis)
        {
            AssertNotNull(si.info.GetId());
            foreach (string file in si.Files())
            {
                CheckHeader(dir, file, namesToExtensions, si.info.GetId());
            }

            if (si.info.GetUseCompoundFile())
            {
                using (Org.Apache.Lucene.Store.Directory cfsDir = si.info.GetCodec().CompoundFormat().GetCompoundReader(dir, si.info, NewIOContext(Random())))
                {
                    foreach (string cfsFile in cfsDir.ListAll())
                    {
                        CheckHeader(cfsDir, cfsFile, namesToExtensions, si.info.GetId());
                    }
                }
            }
        }
    }

    private void CheckHeader(Org.Apache.Lucene.Store.Directory dir, string file, Dictionary<string, string> namesToExtensions, byte[] id)
    {
        using (IndexInput @in = dir.OpenInput(file, IOContext.READONCE))
        {
            int val = CodecUtil.ReadBEInt(@in);
            AssertEquals(file + " has no codec header, instead found: " + val, CodecUtil.CODEC_MAGIC, val);
            string codecName = @in.ReadString();
            AssertFalse(codecName.IsEmpty());
            string extension = IndexFileNames.GetExtension(file);
            if (extension == null)
            {
                AssertTrue(file.StartsWith(IndexFileNames.SEGMENTS));
                extension = "<segments> (not a real extension, designates segments file)";
            }

            string previous = namesToExtensions.Put(codecName, extension);
            if (previous != null && !previous.Equals(extension))
            {
                Fail("extensions " + previous + " and " + extension + " share same codecName " + codecName);
            }

            // read version
            @in.ReadInt();
            // read object id
            CodecUtil.CheckIndexHeaderID(@in, id);
        }
    }
}