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
public class TestAllFilesHaveChecksumFooter : LuceneTestCase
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
        CheckFooters(dir);
        dir.Dispose();
    }

    private void CheckFooters(Org.Apache.Lucene.Store.Directory dir)
    {
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        CheckFooter(dir, sis.GetSegmentsFileName());
        foreach (SegmentCommitInfo si in sis)
        {
            foreach (string file in si.Files())
            {
                CheckFooter(dir, file);
            }

            if (si.info.GetUseCompoundFile())
            {
                using (Org.Apache.Lucene.Store.Directory cfsDir = si.info.GetCodec().CompoundFormat().GetCompoundReader(dir, si.info, NewIOContext(Random())))
                {
                    foreach (string cfsFile in cfsDir.ListAll())
                    {
                        CheckFooter(cfsDir, cfsFile);
                    }
                }
            }
        }
    }

    private void CheckFooter(Org.Apache.Lucene.Store.Directory dir, string file)
    {
        using (IndexInput @in = dir.OpenInput(file, IOContext.READONCE))
        {
            CodecUtil.ChecksumEntireFile(@in);
        }
    }
}