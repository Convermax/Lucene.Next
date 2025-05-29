using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
public class TestIndexWriterConfig : LuceneTestCase
{
    private sealed class MySimilarity : ClassicSimilarity
    {
    }

    public virtual void TestDefaults()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig conf = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        AssertEquals(typeof(MockAnalyzer), conf.GetAnalyzer().GetType());
        AssertNull(conf.GetIndexCommit());
        AssertEquals(typeof(KeepOnlyLastCommitDeletionPolicy), conf.GetIndexDeletionPolicy().GetType());
        AssertEquals(typeof(ConcurrentMergeScheduler), conf.GetMergeScheduler().GetType());
        AssertEquals(OpenMode.CREATE_OR_APPEND, conf.GetOpenMode());
        // we don't need to assert this, it should be unspecified
        AssertTrue(IndexSearcher.GetDefaultSimilarity() == conf.GetSimilarity());
        AssertEquals(IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB, conf.GetRAMBufferSizeMB(), 0.0);
        AssertEquals(IndexWriterConfig.DEFAULT_MAX_BUFFERED_DOCS, conf.GetMaxBufferedDocs());
        AssertEquals(IndexWriterConfig.DEFAULT_READER_POOLING, conf.GetReaderPooling());
        AssertNull(conf.GetMergedSegmentWarmer());
        AssertEquals(typeof(TieredMergePolicy), conf.GetMergePolicy().GetType());
        AssertEquals(typeof(FlushByRamOrCountsPolicy), conf.GetFlushPolicy().GetType());
        AssertEquals(IndexWriterConfig.DEFAULT_RAM_PER_THREAD_HARD_LIMIT_MB, conf.GetRAMPerThreadHardLimitMB());
        AssertEquals(Codec.GetDefault(), conf.GetCodec());
        AssertEquals(InfoStream.GetDefault(), conf.GetInfoStream());
        AssertEquals(IndexWriterConfig.DEFAULT_USE_COMPOUND_FILE_SYSTEM, conf.GetUseCompoundFile());
        AssertTrue(conf.IsCheckPendingFlushOnUpdate());
        // Sanity check - validate that all getters are covered.
        HashSet<string> getters = new HashSet();
        getters.Add("getAnalyzer");
        getters.Add("getIndexCommit");
        getters.Add("getIndexDeletionPolicy");
        getters.Add("getMaxFieldLength");
        getters.Add("getMergeScheduler");
        getters.Add("getOpenMode");
        getters.Add("getSimilarity");
        getters.Add("getWriteLockTimeout");
        getters.Add("getDefaultWriteLockTimeout");
        getters.Add("getMaxBufferedDeleteTerms");
        getters.Add("getRAMBufferSizeMB");
        getters.Add("getMaxBufferedDocs");
        getters.Add("getIndexingChain");
        getters.Add("getMergedSegmentWarmer");
        getters.Add("getMergePolicy");
        getters.Add("getReaderPooling");
        getters.Add("getIndexerThreadPool");
        getters.Add("getFlushPolicy");
        getters.Add("getRAMPerThreadHardLimitMB");
        getters.Add("getCodec");
        getters.Add("getInfoStream");
        getters.Add("getUseCompoundFile");
        getters.Add("isCheckPendingFlushOnUpdate");
        getters.Add("getSoftDeletesField");
        foreach (Method m in typeof(Org.Apache.Lucene.Index.IndexWriterConfig).GetDeclaredMethods())
        {
            if (m.GetDeclaringClass() == typeof(Org.Apache.Lucene.Index.IndexWriterConfig) && m.GetName().StartsWith("get"))
            {
                AssertTrue("method " + m.GetName() + " is not tested for defaults", getters.Contains(m.GetName()));
            }
        }
    }

    public virtual void TestSettersChaining()
    {
        // Ensures that every setter returns IndexWriterConfig to allow chaining.
        HashSet<string> liveSetters = new HashSet();
        HashSet<string> allSetters = new HashSet();
        foreach (Method m in typeof(Org.Apache.Lucene.Index.IndexWriterConfig).GetDeclaredMethods())
        {
            if (m.GetName().StartsWith("set") && !Modifier.IsStatic(m.GetModifiers()))
            {
                allSetters.Add(m.GetName());
                // setters overridden from LiveIndexWriterConfig are returned twice, once with
                // IndexWriterConfig return type and second with LiveIndexWriterConfig. The ones
                // from LiveIndexWriterConfig are marked 'synthetic', so just collect them and
                // assert in the end that we also received them from IWC.
                if (m.IsSynthetic())
                {
                    liveSetters.Add(m.GetName());
                }
                else
                {
                    AssertEquals("method " + m.GetName() + " does not return IndexWriterConfig", typeof(Org.Apache.Lucene.Index.IndexWriterConfig), m.GetReturnType());
                }
            }
        }

        foreach (string setter in liveSetters)
        {
            AssertTrue("setter method not overridden by IndexWriterConfig: " + setter, allSetters.Contains(setter));
        }
    }

    public virtual void TestReuse()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // test that IWC cannot be reused across two IWs
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(null);
        new RandomIndexWriter(Random(), dir, conf).Dispose();
        // this should fail
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            AssertNotNull(new RandomIndexWriter(Random(), dir, conf));
        }));
        dir.Dispose();
    }

    public virtual void TestOverrideGetters()
    {
        // Test that IndexWriterConfig overrides all getters, so that javadocs
        // contain all methods for the users. Also, ensures that IndexWriterConfig
        // doesn't declare getters that are not declared on LiveIWC.
        HashSet<string> liveGetters = new HashSet();
        foreach (Method m in typeof(LiveIndexWriterConfig).GetDeclaredMethods())
        {
            if (m.GetName().StartsWith("get") && !Modifier.IsStatic(m.GetModifiers()))
            {
                liveGetters.Add(m.GetName());
            }
        }

        foreach (Method m in typeof(Org.Apache.Lucene.Index.IndexWriterConfig).GetDeclaredMethods())
        {
            if (m.GetName().StartsWith("get") && !Modifier.IsStatic(m.GetModifiers()))
            {
                AssertEquals("method " + m.GetName() + " not overrided by IndexWriterConfig", typeof(Org.Apache.Lucene.Index.IndexWriterConfig), m.GetDeclaringClass());
                AssertTrue("method " + m.GetName() + " not declared on LiveIndexWriterConfig", liveGetters.Contains(m.GetName()));
            }
        }
    }

    public virtual void TestConstants()
    {
        // Tests that the values of the constants does not change
        AssertEquals(-1, IndexWriterConfig.DISABLE_AUTO_FLUSH);
        AssertEquals(IndexWriterConfig.DISABLE_AUTO_FLUSH, IndexWriterConfig.DEFAULT_MAX_BUFFERED_DELETE_TERMS);
        AssertEquals(IndexWriterConfig.DISABLE_AUTO_FLUSH, IndexWriterConfig.DEFAULT_MAX_BUFFERED_DOCS);
        AssertEquals(16.0, IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB, 0.0);
        AssertEquals(true, IndexWriterConfig.DEFAULT_READER_POOLING);
        AssertEquals(true, IndexWriterConfig.DEFAULT_USE_COMPOUND_FILE_SYSTEM);
    }

    public virtual void TestToString()
    {
        string str = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).ToString();
        foreach (Org.Apache.Lucene.Document.Field f in typeof(Org.Apache.Lucene.Index.IndexWriterConfig).GetDeclaredFields())
        {
            int modifiers = f.GetModifiers();
            if (Modifier.IsStatic(modifiers) && Modifier.IsFinal(modifiers))
            {
                // Skip static final fields, they are only constants
                continue;
            }
            else if ("indexingChain".Equals(f.GetName()))
            {
                // indexingChain is a package-private setting and thus is not output by
                // toString.
                continue;
            }

            if (f.GetName().Equals("inUseByIndexWriter"))
            {
                continue;
            }

            AssertTrue(f.GetName() + " not found in toString", str.IndexOf(f.GetName()) != -1);
        }
    }

    public virtual void TestInvalidValues()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig conf = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        // Test IndexDeletionPolicy
        AssertEquals(typeof(KeepOnlyLastCommitDeletionPolicy), conf.GetIndexDeletionPolicy().GetType());
        conf.SetIndexDeletionPolicy(new SnapshotDeletionPolicy(null));
        AssertEquals(typeof(SnapshotDeletionPolicy), conf.GetIndexDeletionPolicy().GetType());
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            conf.SetIndexDeletionPolicy(null);
        }));
        // Test MergeScheduler
        AssertEquals(typeof(ConcurrentMergeScheduler), conf.GetMergeScheduler().GetType());
        conf.SetMergeScheduler(new SerialMergeScheduler());
        AssertEquals(typeof(SerialMergeScheduler), conf.GetMergeScheduler().GetType());
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            conf.SetMergeScheduler(null);
        }));
        // Test Similarity:
        // we shouldnt assert what the default is, just that it's not null.
        AssertTrue(IndexSearcher.GetDefaultSimilarity() == conf.GetSimilarity());
        conf.SetSimilarity(new MySimilarity());
        AssertEquals(typeof(MySimilarity), conf.GetSimilarity().GetType());
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            conf.SetSimilarity(null);
        }));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            conf.SetMaxBufferedDocs(1);
        }));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            // Disable both MAX_BUF_DOCS and RAM_SIZE_MB
            conf.SetMaxBufferedDocs(4);
            conf.SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
            conf.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        }));
        conf.SetRAMBufferSizeMB(IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB);
        conf.SetMaxBufferedDocs(IndexWriterConfig.DEFAULT_MAX_BUFFERED_DOCS);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            conf.SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        }));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            conf.SetRAMPerThreadHardLimitMB(2048);
        }));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            conf.SetRAMPerThreadHardLimitMB(0);
        }));
        // Test MergePolicy
        AssertEquals(typeof(TieredMergePolicy), conf.GetMergePolicy().GetType());
        conf.SetMergePolicy(new LogDocMergePolicy());
        AssertEquals(typeof(LogDocMergePolicy), conf.GetMergePolicy().GetType());
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            conf.SetMergePolicy(null);
        }));
    }

    public virtual void TestLiveChangeToCFS()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMergePolicy(NewLogMergePolicy(true));
        // Start false:
        iwc.SetUseCompoundFile(false);
        iwc.GetMergePolicy().SetNoCFSRatio(0.0D);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        // Change to true:
        w.GetConfig().SetUseCompoundFile(true);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("field", "foo", Store.NO));
        w.AddDocument(doc);
        w.Commit();
        AssertTrue("Expected CFS after commit", w.NewestSegment().info.GetUseCompoundFile());
        doc.Add(NewStringField("field", "foo", Store.NO));
        w.AddDocument(doc);
        w.Commit();
        w.ForceMerge(1);
        w.Commit();
        // no compound files after merge
        AssertFalse("Expected Non-CFS after merge", w.NewestSegment().info.GetUseCompoundFile());
        MergePolicy lmp = w.GetConfig().GetMergePolicy();
        lmp.SetNoCFSRatio(1.0);
        lmp.SetMaxCFSSegmentSizeMB(Double.POSITIVE_INFINITY);
        w.AddDocument(doc);
        w.ForceMerge(1);
        w.Commit();
        AssertTrue("Expected CFS after merge", w.NewestSegment().info.GetUseCompoundFile());
        w.Dispose();
        dir.Dispose();
    }
}