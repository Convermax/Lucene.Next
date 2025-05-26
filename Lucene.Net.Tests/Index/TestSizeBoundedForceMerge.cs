using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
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
public class TestSizeBoundedForceMerge : LuceneTestCase
{
    private void AddDocs(Org.Apache.Lucene.Index.IndexWriter writer, int numDocs)
    {
        AddDocs(writer, numDocs, false);
    }

    private void AddDocs(Org.Apache.Lucene.Index.IndexWriter writer, int numDocs, bool withID)
    {
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            if (withID)
            {
                doc.Add(new StringField("id", "" + i, Field.Store.NO));
            }

            writer.AddDocument(doc);
        }

        writer.Commit();
    }

    private static Org.Apache.Lucene.Index.IndexWriterConfig NewWriterConfig()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(null);
        // Force using the default codec and not e.g. SimpleText which has a non-deterministic byte size
        // of its segment info due to escape characters.
        conf.SetCodec(TestUtil.GetDefaultCodec());
        conf.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        conf.SetRAMBufferSizeMB(IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB);
        // don't use compound files, because the overhead make size checks unreliable.
        conf.SetUseCompoundFile(false);
        // prevent any merges by default.
        conf.SetMergePolicy(NoMergePolicy.INSTANCE);
        return conf;
    }

    public virtual void TestByteSizeLimit()
    {
        // tests that the max merge size constraint is applied during forceMerge.
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        // Prepare an index w/ several small segments and a large one.
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        int numSegments = 15;
        for (int i = 0; i < numSegments; i++)
        {
            int numDocs = i == 7 ? 30 : 1;
            AddDocs(writer, numDocs);
        }

        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        int numberOfSegmentsOfMinimumSize = 1;
        for (int i = 1; i < sis.Count(); ++i)
        {
            if (sis.Info(i).SizeInBytes() == sis.Info(0).SizeInBytes())
            {
                numberOfSegmentsOfMinimumSize++;
            }
        }

        AssertEquals(numSegments - 1, numberOfSegmentsOfMinimumSize);
        double min = sis.Info(0).SizeInBytes();
        conf = NewWriterConfig();
        LogByteSizeMergePolicy lmp = new LogByteSizeMergePolicy();
        lmp.SetMaxMergeMBForForcedMerge(min / (1 << 20));
        conf.SetMergePolicy(lmp);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.ForceMerge(1);
        writer.Dispose();
        // Should only be 3 segments in the index, because one of them exceeds the size limit
        sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(3, sis.Count);
    }

    public virtual void TestNumDocsLimit()
    {
        // tests that the max merge docs constraint is applied during forceMerge.
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        // Prepare an index w/ several small segments and a large one.
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        AddDocs(writer, 5);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        writer.Dispose();
        conf = NewWriterConfig();
        LogMergePolicy lmp = new LogDocMergePolicy();
        lmp.SetMaxMergeDocs(3);
        conf.SetMergePolicy(lmp);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.ForceMerge(1);
        writer.Dispose();
        // Should only be 3 segments in the index, because one of them exceeds the size limit
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(3, sis.Count);
    }

    public virtual void TestLastSegmentTooLarge()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        AddDocs(writer, 5);
        writer.Dispose();
        conf = NewWriterConfig();
        LogMergePolicy lmp = new LogDocMergePolicy();
        lmp.SetMaxMergeDocs(3);
        conf.SetMergePolicy(lmp);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.ForceMerge(1);
        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(2, sis.Count);
    }

    public virtual void TestFirstSegmentTooLarge()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        AddDocs(writer, 5);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        writer.Dispose();
        conf = NewWriterConfig();
        LogMergePolicy lmp = new LogDocMergePolicy();
        lmp.SetMaxMergeDocs(3);
        conf.SetMergePolicy(lmp);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.ForceMerge(1);
        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(2, sis.Count);
    }

    public virtual void TestAllSegmentsSmall()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        writer.Dispose();
        conf = NewWriterConfig();
        LogMergePolicy lmp = new LogDocMergePolicy();
        lmp.SetMaxMergeDocs(3);
        conf.SetMergePolicy(lmp);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.ForceMerge(1);
        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(1, sis.Count);
    }

    public virtual void TestAllSegmentsLarge()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        writer.Dispose();
        conf = NewWriterConfig();
        LogMergePolicy lmp = new LogDocMergePolicy();
        lmp.SetMaxMergeDocs(2);
        conf.SetMergePolicy(lmp);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.ForceMerge(1);
        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(3, sis.Count);
    }

    public virtual void TestOneLargeOneSmall()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        AddDocs(writer, 3);
        AddDocs(writer, 5);
        AddDocs(writer, 3);
        AddDocs(writer, 5);
        writer.Dispose();
        conf = NewWriterConfig();
        LogMergePolicy lmp = new LogDocMergePolicy();
        lmp.SetMaxMergeDocs(3);
        conf.SetMergePolicy(lmp);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.ForceMerge(1);
        writer.Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(4, sis.Count);
    }

    public virtual void TestMergeFactor()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        AddDocs(writer, 5);
        AddDocs(writer, 3);
        AddDocs(writer, 3);
        writer.Dispose();
        conf = NewWriterConfig();
        LogMergePolicy lmp = new LogDocMergePolicy();
        lmp.SetMaxMergeDocs(3);
        lmp.SetMergeFactor(2);
        conf.SetMergePolicy(lmp);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.ForceMerge(1);
        writer.Dispose();
        // Should only be 4 segments in the index, because of the merge factor and
        // max merge docs settings.
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(4, sis.Count);
    }

    public virtual void TestSingleMergeableSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        AddDocs(writer, 3);
        AddDocs(writer, 5);
        AddDocs(writer, 3);
        // delete the last document, so that the last segment is merged.
        writer.DeleteDocuments(new Term("id", "10"));
        writer.Dispose();
        conf = NewWriterConfig();
        LogMergePolicy lmp = new LogDocMergePolicy();
        lmp.SetMaxMergeDocs(3);
        conf.SetMergePolicy(lmp);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.ForceMerge(1);
        writer.Dispose();
        // Verify that the last segment does not have deletions.
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(3, sis.Count);
        AssertFalse(sis.Info(2).HasDeletions());
    }

    public virtual void TestSingleNonMergeableSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        AddDocs(writer, 3, true);
        writer.Dispose();
        conf = NewWriterConfig();
        LogMergePolicy lmp = new LogDocMergePolicy();
        lmp.SetMaxMergeDocs(3);
        conf.SetMergePolicy(lmp);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.ForceMerge(1);
        writer.Dispose();
        // Verify that the last segment does not have deletions.
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(1, sis.Count);
    }

    public virtual void TestSingleMergeableTooLargeSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewWriterConfig();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        AddDocs(writer, 5, true);
        writer.DeleteDocuments(new Term("id", "4"));
        writer.Dispose();
        conf = NewWriterConfig();
        LogMergePolicy lmp = new LogDocMergePolicy();
        lmp.SetMaxMergeDocs(2);
        conf.SetMergePolicy(lmp);
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.ForceMerge(1);
        writer.Dispose();
        // Verify that the last segment does not have deletions.
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(1, sis.Count);
        AssertTrue(sis.Info(0).HasDeletions());
    }
}
