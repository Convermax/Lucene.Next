using Lucene.Codecs;
using Lucene.Document;
using static Lucene.Document.Field;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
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
using System.Reflection;

namespace Lucene.Index;
public class TestIndexWriterConfig : LuceneTestCase
{
    private sealed class MySimilarity : ClassicSimilarity
    {
    }

    public virtual void TestDefaults()
    {
        Lucene.Index.IndexWriterConfig conf = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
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
        HashSet<string> getters = new HashSet<string>();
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
        foreach (MethodInfo m in typeof(Lucene.Index.IndexWriterConfig).GetMethods(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static))
        {
            if (m.DeclaringType == typeof(Lucene.Index.IndexWriterConfig) && m.Name.StartsWith("get"))
            {
                AssertTrue("method " + m.Name + " is not tested for defaults", getters.Contains(m.Name));
            }
        }
    }

    public virtual void TestSettersChaining()
    {
        // Ensures that every setter returns IndexWriterConfig to allow chaining.
        HashSet<string> liveSetters = new HashSet<string>();
        HashSet<string> allSetters = new HashSet<string>();
        foreach (Method m in typeof(Lucene.Index.IndexWriterConfig).GetMethods(BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static|BindingFlags.Instance))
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
                    AssertEquals("method " + m.GetName() + " does not return IndexWriterConfig", typeof(Lucene.Index.IndexWriterConfig), m.GetReturnType());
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
        Lucene.Store.Directory dir = NewDirectory();
        // test that IWC cannot be reused across two IWs
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(null);
        new RandomIndexWriter(Random(), dir, conf).Dispose();
        // this should fail
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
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
        HashSet<string> liveGetters = new HashSet<string>();
        foreach (MethodInfo m in typeof(LiveIndexWriterConfig).GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
        {
            if (m.Name.StartsWith("Get") && !Modifier.IsStatic(m.GetModifiers()))
            {
                liveGetters.Add(m.Name);
            }
        }

        foreach (MethodInfo m in typeof(Lucene.Index.IndexWriterConfig).GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
        {
            if (m.Name.StartsWith("Get") && !Modifier.IsStatic(m.GetModifiers()))
            {
                AssertEquals("method " + m.GetName() + " not overridden by IndexWriterConfig", typeof(Lucene.Index.IndexWriterConfig), m.GetDeclaringClass());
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
        string str = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).ToString();
        foreach (System.Reflection.FieldInfo f in typeof(Lucene.Index.IndexWriterConfig).GetDeclaredFields())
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
        Lucene.Index.IndexWriterConfig conf = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        // Test IndexDeletionPolicy
        AssertEquals(typeof(KeepOnlyLastCommitDeletionPolicy), conf.GetIndexDeletionPolicy().GetType());
        conf.SetIndexDeletionPolicy(new SnapshotDeletionPolicy(null));
        AssertEquals(typeof(SnapshotDeletionPolicy), conf.GetIndexDeletionPolicy().GetType());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            conf.SetIndexDeletionPolicy(null);
        }));
        // Test MergeScheduler
        AssertEquals(typeof(ConcurrentMergeScheduler), conf.GetMergeScheduler().GetType());
        conf.SetMergeScheduler(new SerialMergeScheduler());
        AssertEquals(typeof(SerialMergeScheduler), conf.GetMergeScheduler().GetType());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            conf.SetMergeScheduler(null);
        }));
        // Test Similarity:
        // we shouldnt assert what the default is, just that it's not null.
        AssertTrue(IndexSearcher.GetDefaultSimilarity() == conf.GetSimilarity());
        conf.SetSimilarity(new MySimilarity());
        AssertEquals(typeof(MySimilarity), conf.GetSimilarity().GetType());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            conf.SetSimilarity(null);
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            conf.SetMaxBufferedDocs(1);
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            // Disable both MAX_BUF_DOCS and RAM_SIZE_MB
            conf.SetMaxBufferedDocs(4);
            conf.SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
            conf.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        }));
        conf.SetRAMBufferSizeMB(IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB);
        conf.SetMaxBufferedDocs(IndexWriterConfig.DEFAULT_MAX_BUFFERED_DOCS);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            conf.SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            conf.SetRAMPerThreadHardLimitMB(2048);
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            conf.SetRAMPerThreadHardLimitMB(0);
        }));
        // Test MergePolicy
        AssertEquals(typeof(TieredMergePolicy), conf.GetMergePolicy().GetType());
        conf.SetMergePolicy(new LogDocMergePolicy());
        AssertEquals(typeof(LogDocMergePolicy), conf.GetMergePolicy().GetType());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            conf.SetMergePolicy(null);
        }));
    }

    public virtual void TestLiveChangeToCFS()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetMergePolicy(NewLogMergePolicy());
        // Start false:
        iwc.SetUseCompoundFile(false);
        iwc.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        // Change to true:
        w.GetConfig().SetUseCompoundFile(true);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "foo", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        AssertTrue("Expected CFS after commit", w.NewestSegment().info.GetUseCompoundFile());
        doc.Add(NewStringField("field", "foo", Field.Store.NO));
        w.AddDocument(doc);
        w.Commit();
        w.ForceMerge(1);
        w.Commit();
        // no compound files after merge
        AssertFalse("Expected Non-CFS after merge", w.NewestSegment().info.GetUseCompoundFile());
        w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(true);
        w.GetConfig().GetCodec().CompoundFormat().SetMaxCFSSegmentSizeMB(double.PositiveInfinity);
        w.AddDocument(doc);
        w.ForceMerge(1);
        w.Commit();
        AssertTrue("Expected CFS after merge", w.NewestSegment().info.GetUseCompoundFile());
        w.Dispose();
        dir.Dispose();
    }
}