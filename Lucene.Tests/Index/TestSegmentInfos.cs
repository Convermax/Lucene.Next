using J2N;
using Lucene.Codecs;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Mockfile;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using Version = Lucene.Util.Version;

namespace Lucene.Index;

public class TestSegmentInfos : LuceneTestCase
{
    public virtual void TestIllegalCreatedVersion()
    {
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new SegmentInfos(5)));
        AssertEquals("indexCreatedVersionMajor must be >= 6, got: 5", e.GetMessage());
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new SegmentInfos(Version.LATEST.major + 1)));
        AssertEquals("indexCreatedVersionMajor is in the future: " + (Version.LATEST.major + 1), e.GetMessage());
    }

    // LUCENE-5954
    public virtual void TestVersionsNoSegments()
    {
        SegmentInfos sis = new SegmentInfos(Version.LATEST.major);
        BaseDirectoryWrapper dir = NewDirectory();
        dir.SetCheckIndexOnClose(false);
        sis.Commit(dir);
        sis = SegmentInfos.ReadLatestCommit(dir);
        AssertNull(sis.GetMinSegmentLuceneVersion());
        AssertEquals(Version.LATEST, sis.GetCommitLuceneVersion());
        dir.Dispose();
    }

    // LUCENE-5954
    public virtual void TestVersionsOneSegment()
    {
        BaseDirectoryWrapper dir = NewDirectory();
        dir.SetCheckIndexOnClose(false);
        byte[] id = StringHelper.RandomId();
        Codec codec = Codec.GetDefault();
        SegmentInfos sis = new SegmentInfos(Version.LATEST.major);
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, Version.LUCENE_11_0_0, Version.LUCENE_11_0_0, "_0", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        SegmentCommitInfo commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
        sis.Add(commitInfo);
        sis.Commit(dir);
        sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(Version.LUCENE_11_0_0, sis.GetMinSegmentLuceneVersion());
        AssertEquals(Version.LATEST, sis.GetCommitLuceneVersion());
        dir.Dispose();
    }

    // LUCENE-5954
    public virtual void TestVersionsTwoSegments()
    {
        BaseDirectoryWrapper dir = NewDirectory();
        dir.SetCheckIndexOnClose(false);
        byte[] id = StringHelper.RandomId();
        Codec codec = Codec.GetDefault();
        SegmentInfos sis = new SegmentInfos(Version.LATEST.major);
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, Version.LUCENE_11_0_0, Version.LUCENE_11_0_0, "_0", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        SegmentCommitInfo commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
        sis.Add(commitInfo);
        info = new Lucene.Index.SegmentInfo(dir, Version.LUCENE_11_0_0, Version.LUCENE_11_0_0, "_1", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
        sis.Add(commitInfo);
        sis.Commit(dir);
        byte[] commitInfoId0 = sis.Info(0).GetId();
        byte[] commitInfoId1 = sis.Info(1).GetId();
        sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(Version.LUCENE_11_0_0, sis.GetMinSegmentLuceneVersion());
        AssertEquals(Version.LATEST, sis.GetCommitLuceneVersion());
        AssertEquals(StringHelper.IdToString(commitInfoId0), StringHelper.IdToString(sis.Info(0).GetId()));
        AssertEquals(StringHelper.IdToString(commitInfoId1), StringHelper.IdToString(sis.Info(1).GetId()));
        dir.Dispose();
    }

    /// <summary>
    /// Test toString method
    /// </summary>
    public virtual void TestToString()
    {
        Lucene.Index.SegmentInfo si;
        Lucene.Store.Directory dir = NewDirectory();
        Codec codec = Codec.GetDefault();
        // diagnostics map
        Dictionary<string, string> diagnostics = Map.Of("key1", "value1", "key2", "value2");
        // attributes map
        Dictionary<string, string> attributes = Map.Of("akey1", "value1", "akey2", "value2");
        // diagnostics X, attributes X
        si = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "TEST", 10000, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), new Dictionary<string, string>(), Sort.INDEXORDER);
        AssertEquals("TEST(" + Version.LATEST.ToString() + ")" + ":C10000" + ":[indexSort=<doc>]", si.ToStringVerbose());
        AssertEquals("TEST(" + Version.LATEST.ToString() + ")" + ":C10000", si.ToString());
        // diagnostics O, attributes X
        si = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "TEST", 10000, false, false, codec, diagnostics, StringHelper.RandomId(), new Dictionary<string, string>(), Sort.INDEXORDER);
        AssertEquals("TEST(" + Version.LATEST.ToString() + ")" + ":C10000" + ":[indexSort=<doc>]" + ":[diagnostics=" + diagnostics.MapToString() + "]", si.ToStringVerbose());
        AssertEquals("TEST(" + Version.LATEST.ToString() + ")" + ":C10000", si.ToString());
        // diagnostics X, attributes O
        si = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "TEST", 10000, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), attributes, Sort.INDEXORDER);
        AssertEquals("TEST(" + Version.LATEST.ToString() + ")" + ":C10000" + ":[indexSort=<doc>]" + ":[attributes=" + attributes.MapToString() + "]", si.ToStringVerbose());
        AssertEquals("TEST(" + Version.LATEST.ToString() + ")" + ":C10000", si.ToString());
        // diagnostics O, attributes O
        si = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "TEST", 10000, false, false, codec, diagnostics, StringHelper.RandomId(), attributes, Sort.INDEXORDER);
        AssertEquals("TEST(" + Version.LATEST.ToString() + ")" + ":C10000" + ":[indexSort=<doc>]" + ":[diagnostics=" + diagnostics.MapToString() + "]" + ":[attributes=" + attributes.MapToString() + "]", si.ToStringVerbose());
        AssertEquals("TEST(" + Version.LATEST.ToString() + ")" + ":C10000", si.ToString());
        dir.Dispose();
    }

    public virtual void TestIDChangesOnAdvance()
    {
        using (BaseDirectoryWrapper dir = NewDirectory())
        {
            dir.SetCheckIndexOnClose(false);
            byte[] id = StringHelper.RandomId();
            Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, Version.LUCENE_10_0_0, Version.LUCENE_10_0_0, "_0", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), null);
            SegmentCommitInfo commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, id);
            AssertEquals(StringHelper.IdToString(id), StringHelper.IdToString(commitInfo.GetId()));
            commitInfo.AdvanceDelGen();
            AssertNotEquals(StringHelper.IdToString(id), StringHelper.IdToString(commitInfo.GetId()));
            id = commitInfo.GetId();
            commitInfo.AdvanceDocValuesGen();
            AssertNotEquals(StringHelper.IdToString(id), StringHelper.IdToString(commitInfo.GetId()));
            id = commitInfo.GetId();
            commitInfo.AdvanceFieldInfosGen();
            AssertNotEquals(StringHelper.IdToString(id), StringHelper.IdToString(commitInfo.GetId()));
            SegmentCommitInfo clone = commitInfo.Clone();
            id = commitInfo.GetId();
            AssertEquals(StringHelper.IdToString(id), StringHelper.IdToString(commitInfo.GetId()));
            AssertEquals(StringHelper.IdToString(id), StringHelper.IdToString(clone.GetId()));
            commitInfo.AdvanceFieldInfosGen();
            AssertNotEquals(StringHelper.IdToString(id), StringHelper.IdToString(commitInfo.GetId()));
            AssertEquals("clone changed but shouldn't", StringHelper.IdToString(id), StringHelper.IdToString(clone.GetId()));
        }
    }

    public virtual void TestBitFlippedTriggersCorruptIndexException()
    {
        BaseDirectoryWrapper dir = NewDirectory();
        dir.SetCheckIndexOnClose(false);
        byte[] id = StringHelper.RandomId();
        Codec codec = Codec.GetDefault();
        SegmentInfos sis = new SegmentInfos(Version.LATEST.major);
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "_0", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        SegmentCommitInfo commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
        sis.Add(commitInfo);
        info = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "_1", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
        sis.Add(commitInfo);
        sis.Commit(dir);
        BaseDirectoryWrapper corruptDir = NewDirectory();
        corruptDir.SetCheckIndexOnClose(false);
        bool corrupt = false;
        foreach (string file in dir.ListAll())
        {
            if (file.StartsWith(IndexFileNames.SEGMENTS))
            {
                using (IndexInput @in = dir.OpenInput(file, IOContext.READONCE))
                using (Lucene.Store.IndexOutput @out = corruptDir.CreateOutput(file, IOContext.DEFAULT))
                {
                    long corruptIndex = TestUtil.NextLong(Random(), 0, @in.Length() - 1);
                    @out.CopyBytes(@in, corruptIndex);
                    int b = (int)(uint)(@in.ReadByte()) + TestUtil.NextInt(Random(), 0x01, 0xff);
                    @out.WriteByte((byte)(b));
                    @out.CopyBytes(@in, @in.Length() - @in.GetFilePointer());
                }

                try
                {
                    using (IndexInput @in = corruptDir.OpenInput(file, IOContext.READONCE))
                    {
                        CodecUtil.ChecksumEntireFile(@in);
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("TEST: Altering the file did not update the checksum, aborting...");
                        }

                        return;
                    }
                }
                catch (Lucene.Index.CorruptIndexException _)
                {
                }

                corrupt = true;
            }
            else if (ExtrasFS.IsExtra(file) == false)
            {
                corruptDir.CopyFrom(dir, file, file, IOContext.DEFAULT);
            }
        }

        AssertTrue("No segments file found", corrupt);
        ExpectThrowsAnyOf<Exception>(DummyArrays.AsList(typeof(Lucene.Index.CorruptIndexException), typeof(IndexFormatTooOldException), typeof(IndexFormatTooNewException)), (() => SegmentInfos.ReadLatestCommit(corruptDir)));
        dir.Dispose();
        corruptDir.Dispose();
    }

    /// <summary>
    /// A corrupt doc-values overlay delta count must not cause a huge allocation.
    /// </summary>
    public virtual void TestCorruptDocValuesOverlayDeltaCount()
    {
        using (BaseDirectoryWrapper dir = NewDirectory())
        {
            dir.SetCheckIndexOnClose(false);
            Codec codec = Codec.GetDefault();
            Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "_0", 1, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), null);
            info.SetFiles(Collections.EmptySet<string>());
            codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
            SegmentCommitInfo commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
            commitInfo.SetDocValuesOverlay(0, 1, new long[] { 2 });
            SegmentInfos sis = new SegmentInfos(Version.LATEST.major);
            sis.Add(commitInfo);
            sis.Commit(dir);

            byte[] bytes;
            using (IndexInput @in = dir.OpenInput(sis.GetSegmentsFileName(), IOContext.READONCE))
            {
                bytes = new byte[MathUtils.ToIntExact(@in.Length())];
                @in.ReadBytes(bytes, 0, bytes.Length);
            }
            // The delta count is followed by one delta, the empty commit user data and the footer.
            int pos = bytes.Length - CodecUtil.FooterLength() - 1 - sizeof(long) - sizeof(int);
            AssertEquals(1, (int)BitUtil.VH_BE_INT.Get(bytes, pos));
            BitUtil.VH_BE_INT.Set(bytes, pos, int.MaxValue);

            ChecksumIndexInput corrupt = new BufferedChecksumIndexInput(new ByteBuffersIndexInput(new ByteBuffersDataInput(ListUtils.Of(Special.ByteBuffer.Wrap(bytes))), "corrupt"));
            Lucene.Index.CorruptIndexException e = ExpectThrows<Lucene.Index.CorruptIndexException>(typeof(Lucene.Index.CorruptIndexException), () => SegmentInfos.ReadCommit(dir, corrupt, sis.GetGeneration()));
            // The checksum failure is thrown, with the delta count check suppressed.
            AssertTrue(DummyArrays.Stream(e.GetSuppressed()).AnyMatch(t => t.GetMessage().Contains("doc-values overlay delta count")));
        }
    }

    /// <summary>
    /// Test addDiagnostics method
    /// </summary>
    public virtual void TestAddDiagnostics()
    {
        Lucene.Index.SegmentInfo si;
        Lucene.Store.Directory dir = NewDirectory();
        Codec codec = Codec.GetDefault();
        // diagnostics map
        Dictionary<string, string> diagnostics = Map.Of("key1", "value1", "key2", "value2");
        // adds an additional key/value pair
        si = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "TEST", 10000, false, false, codec, diagnostics, StringHelper.RandomId(), new Dictionary<string, string>(), Sort.INDEXORDER);
        si.AddDiagnostics(Map.Of("key3", "value3"));
        AssertEquals(Map.Of("key1", "value1", "key2", "value2", "key3", "value3"), si.GetDiagnostics());
        // modifies an existing key/value pair
        si = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "TEST", 10000, false, false, codec, diagnostics, StringHelper.RandomId(), new Dictionary<string, string>(), Sort.INDEXORDER);
        si.AddDiagnostics(Map.Of("key2", "foo"));
        AssertEquals(Map.Of("key1", "value1", "key2", "foo"), si.GetDiagnostics());
        dir.Dispose();
    }
}
