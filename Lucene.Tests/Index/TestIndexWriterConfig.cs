using System.Reflection;
using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestIndexWriterConfig : LuceneTestCase
{
    private sealed class MySimilarity : ClassicSimilarity
    {
    }

    public virtual void TestDefaults()
    {
        IndexWriterConfig conf = new IndexWriterConfig(new MockAnalyzer(Random()));
        AssertEquals(typeof(MockAnalyzer), conf.Analyzer.GetType());
        AssertNull(conf.IndexCommit);
        AssertEquals(typeof(KeepOnlyLastCommitDeletionPolicy), conf.IndexDeletionPolicy.GetType());
        AssertEquals(typeof(ConcurrentMergeScheduler), conf.MergeScheduler.GetType());
        AssertEquals(OpenMode.CreateOrAppend, conf.OpenMode);
        // we don't need to assert this, it should be unspecified
        AssertTrue(IndexSearcher.DefaultSimilarity == conf.Similarity);
        AssertEquals(IndexWriterConfig.DefaultRamBufferSizeMb, conf.RAMBufferSizeMB, 0.0);
        AssertEquals(IndexWriterConfig.DefaultMaxBufferedDocs, conf.MaxBufferedDocs);
        AssertEquals(IndexWriterConfig.DefaultReaderPooling, conf.ReaderPooling);
        AssertNull(conf.MergedSegmentWarmer);
        AssertEquals(typeof(TieredMergePolicy), conf.MergePolicy.GetType());
        AssertEquals(typeof(FlushByRamOrCountsPolicy), conf.FlushPolicy.GetType());
        AssertEquals(IndexWriterConfig.DefaultRamPerThreadHardLimitMb, conf.RAMPerThreadHardLimitMB);
        AssertEquals(Codec.Default, conf.Codec);
        AssertEquals(InfoStream.Default, conf.InfoStream);
        AssertEquals(IndexWriterConfig.DefaultUseCompoundFileSystem, conf.UseCompoundFile);
        AssertTrue(conf.IsCheckPendingFlushOnUpdate);
        AssertEquals(Version.Latest.Major, conf.IndexCreatedVersionMajor);
        AssertEquals(IndexWriterConfig.DefaultMaxDocValuesOverlays, conf.MaxDocValuesOverlays);
        AssertEquals(IndexWriterConfig.DefaultCommitOnClose, conf.CommitOnClose);
        AssertEquals(IndexWriterConfig.DefaultMaxFullFlushMergeWaitMillis, conf.MaxFullFlushMergeWaitMillis);
        AssertNull(conf.IndexSort);
        AssertNull(conf.LeafSorter);
        AssertEquals(IIndexWriterEventListener.NoOpListener, conf.IndexWriterEventListener);
        AssertNull(conf.ParentField);
        // Sanity check - validate that all getters are covered.
        HashSet<string> getters = new HashSet<string>();
        getters.Add("Analyzer");
        getters.Add("IndexCommit");
        getters.Add("IndexCreatedVersionMajor");
        getters.Add("IndexDeletionPolicy");
        getters.Add("MaxFieldLength");
        getters.Add("MergeScheduler");
        getters.Add("OpenMode");
        getters.Add("Similarity");
        getters.Add("WriteLockTimeout");
        getters.Add("DefaultWriteLockTimeout");
        getters.Add("MaxBufferedDeleteTerms");
        getters.Add("RAMBufferSizeMB");
        getters.Add("MaxBufferedDocs");
        getters.Add("MaxDocValuesOverlays");
        getters.Add("IndexingChain");
        getters.Add("MergedSegmentWarmer");
        getters.Add("MergePolicy");
        getters.Add("ReaderPooling");
        getters.Add("IndexerThreadPool");
        getters.Add("FlushPolicy");
        getters.Add("RAMPerThreadHardLimitMB");
        getters.Add("Codec");
        getters.Add("CommitOnClose");
        getters.Add("InfoStream");
        getters.Add("UseCompoundFile");
        getters.Add("IsCheckPendingFlushOnUpdate");
        getters.Add("MaxFullFlushMergeWaitMillis");
        getters.Add("IndexSort");
        getters.Add("LeafSorter");
        getters.Add("SoftDeletesField");
        getters.Add("IndexWriterEventListener");
        getters.Add("ParentField");
        foreach (PropertyInfo m in typeof(IndexWriterConfig).GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
        {
            if (m.DeclaringType == typeof(IndexWriterConfig))
            {
                AssertTrue("property " + m.Name + " is not tested for defaults", getters.Contains(m.Name));
            }
        }
    }

    public virtual void TestSettersChaining()
    {
        // Ensures no setter returns the config object and that all live settings stay writable on IndexWriterConfig.
        foreach (MethodInfo m in typeof(IndexWriterConfig).GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
        {
            if (m.Name.StartsWith("Set") && !m.IsStatic)
            {
                AssertNotEquals("method " + m.Name + " should not return IndexWriterConfig", typeof(IndexWriterConfig), m.ReturnType);
                AssertNotEquals("method " + m.Name + " should not return LiveIndexWriterConfig", typeof(LiveIndexWriterConfig), m.ReturnType);
            }
        }

        foreach (PropertyInfo p in typeof(LiveIndexWriterConfig).GetProperties(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (p.CanWrite)
            {
                PropertyInfo child = typeof(IndexWriterConfig).GetProperty(p.Name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                AssertNotNull("property missing on IndexWriterConfig: " + p.Name, child);
                AssertTrue("property not writable on IndexWriterConfig: " + p.Name, child.CanWrite);
            }
        }
    }

    public virtual void TestReuse()
    {
        Directory dir = NewDirectory();
        // test that IWC cannot be reused across two IWs
        IndexWriterConfig conf = NewIndexWriterConfig();
        new RandomIndexWriter(Random(), dir, conf).Dispose();
        // this should fail
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () =>
        {
            AssertNotNull(new RandomIndexWriter(Random(), dir, conf));
        });
        dir.Dispose();
    }

    public virtual void TestOverrideGetters()
    {
        // Test that IndexWriterConfig overrides all getters, so that javadocs
        // contain all methods for the users. Also, ensures that IndexWriterConfig
        // doesn't declare getters that are not declared on LiveIWC.
        HashSet<string> liveGetters = new HashSet<string>();
        foreach (PropertyInfo m in typeof(LiveIndexWriterConfig).GetProperties(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            liveGetters.Add(m.Name);
        }

        foreach (PropertyInfo m in typeof(IndexWriterConfig).GetProperties(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            AssertEquals("property " + m.Name + " not overridden by IndexWriterConfig", typeof(IndexWriterConfig), m.DeclaringType);
            AssertTrue("property " + m.Name + " not declared on LiveIndexWriterConfig", liveGetters.Contains(m.Name));
        }
    }

    public virtual void TestConstants()
    {
        // Tests that the values of the constants does not change
        AssertEquals(-1, IndexWriterConfig.DisableAutoFlush);
        AssertEquals(IndexWriterConfig.DisableAutoFlush, IndexWriterConfig.DefaultMaxBufferedDeleteTerms);
        AssertEquals(IndexWriterConfig.DisableAutoFlush, IndexWriterConfig.DefaultMaxBufferedDocs);
        AssertEquals(16.0, IndexWriterConfig.DefaultRamBufferSizeMb, 0.0);
        AssertEquals(true, IndexWriterConfig.DefaultReaderPooling);
        AssertEquals(true, IndexWriterConfig.DefaultUseCompoundFileSystem);
    }

    public virtual void TestToString()
    {
        string str = new IndexWriterConfig(new MockAnalyzer(Random())).ToString();
        foreach (System.Reflection.FieldInfo f in typeof(IndexWriterConfig).GetDeclaredFields())
        {
            if (f.IsStatic)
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
        IndexWriterConfig conf = new IndexWriterConfig(new MockAnalyzer(Random()));
        // Test IndexDeletionPolicy
        AssertEquals(typeof(KeepOnlyLastCommitDeletionPolicy), conf.IndexDeletionPolicy.GetType());
        conf.IndexDeletionPolicy = new SnapshotDeletionPolicy(null);
        AssertEquals(typeof(SnapshotDeletionPolicy), conf.IndexDeletionPolicy.GetType());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            conf.IndexDeletionPolicy = null;
        });
        // Test MergeScheduler
        AssertEquals(typeof(ConcurrentMergeScheduler), conf.MergeScheduler.GetType());
        conf.MergeScheduler = new SerialMergeScheduler();
        AssertEquals(typeof(SerialMergeScheduler), conf.MergeScheduler.GetType());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            conf.MergeScheduler = null;
        });
        // Test Similarity:
        // we shouldnt assert what the default is, just that it's not null.
        AssertTrue(IndexSearcher.DefaultSimilarity == conf.Similarity);
        conf.Similarity = new MySimilarity();
        AssertEquals(typeof(MySimilarity), conf.Similarity.GetType());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            conf.Similarity = null;
        });
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            conf.MaxBufferedDocs = 1;
        });
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            // Disable both MAX_BUF_DOCS and RAM_SIZE_MB
            conf.MaxBufferedDocs = 4;
            conf.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
            conf.MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush;
        });
        conf.RAMBufferSizeMB = IndexWriterConfig.DefaultRamBufferSizeMb;
        conf.MaxBufferedDocs = IndexWriterConfig.DefaultMaxBufferedDocs;
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            conf.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
        });
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            conf.RAMPerThreadHardLimitMB = 2048;
        });
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            conf.RAMPerThreadHardLimitMB = 0;
        });
        // Test MergePolicy
        AssertEquals(typeof(TieredMergePolicy), conf.MergePolicy.GetType());
        conf.MergePolicy = new LogDocMergePolicy();
        AssertEquals(typeof(LogDocMergePolicy), conf.MergePolicy.GetType());
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            conf.MergePolicy = null;
        });
    }

    public virtual void TestLiveChangeToCFS()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        // Start false:
        iwc.UseCompoundFile = false;
        iwc.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        IndexWriter w = new IndexWriter(dir, iwc);
        // Change to true:
        w.Config.UseCompoundFile = true;
        Document doc = new Document();
        doc.Add(NewStringField("field", "foo", Field.Store.No));
        w.AddDocument(doc);
        w.Commit();
        AssertTrue("Expected CFS after commit", w.NewestSegment().Info.UseCompoundFile);
        doc.Add(NewStringField("field", "foo", Field.Store.No));
        w.AddDocument(doc);
        w.Commit();
        w.ForceMerge(1);
        w.Commit();
        // no compound files after merge
        AssertFalse("Expected Non-CFS after merge", w.NewestSegment().Info.UseCompoundFile);
        w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = true;
        w.Config.Codec.CompoundFormat.MaxCFSSegmentSizeMB = double.PositiveInfinity;
        w.AddDocument(doc);
        w.ForceMerge(1);
        w.Commit();
        AssertTrue("Expected CFS after merge", w.NewestSegment().Info.UseCompoundFile);
        w.Dispose();
        dir.Dispose();
    }
}
