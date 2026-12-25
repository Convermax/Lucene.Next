using Lucene.Codecs;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.MockFile;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestSegmentInfos : LuceneTestCase
{
    public virtual void TestIllegalCreatedVersion()
    {
        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new SegmentInfos(5));
        AssertEquals("indexCreatedVersionMajor must be >= 6, got: 5", e.GetMessage());
        e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new SegmentInfos(Version.Latest.major + 1));
        AssertEquals("indexCreatedVersionMajor is in the future: " + (Version.Latest.major + 1), e.GetMessage());
    }

    // LUCENE-5954
    public virtual void TestVersionsNoSegments()
    {
        SegmentInfos sis = new SegmentInfos(Version.Latest.major);
        BaseDirectoryWrapper dir = NewDirectory();
        dir.SetCheckIndexOnClose(false);
        sis.Commit(dir);
        sis = SegmentInfos.ReadLatestCommit(dir);
        AssertNull(sis.GetMinSegmentLuceneVersion());
        AssertEquals(Version.Latest, sis.GetCommitLuceneVersion());
        dir.Dispose();
    }

    // LUCENE-5954
    public virtual void TestVersionsOneSegment()
    {
        BaseDirectoryWrapper dir = NewDirectory();
        dir.SetCheckIndexOnClose(false);
        byte[] id = StringHelper.RandomId();
        Codec codec = Codec.GetDefault();
        SegmentInfos sis = new SegmentInfos(Version.Latest.major);
        SegmentInfo info = new SegmentInfo(dir, Version.Lucene11_0_0, Version.Lucene11_0_0, "_0", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.Default);
        SegmentCommitInfo commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
        sis.Add(commitInfo);
        sis.Commit(dir);
        sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(Version.Lucene11_0_0, sis.GetMinSegmentLuceneVersion());
        AssertEquals(Version.Latest, sis.GetCommitLuceneVersion());
        dir.Dispose();
    }

    // LUCENE-5954
    public virtual void TestVersionsTwoSegments()
    {
        BaseDirectoryWrapper dir = NewDirectory();
        dir.SetCheckIndexOnClose(false);
        byte[] id = StringHelper.RandomId();
        Codec codec = Codec.GetDefault();
        SegmentInfos sis = new SegmentInfos(Version.Latest.major);
        SegmentInfo info = new SegmentInfo(dir, Version.Lucene11_0_0, Version.Lucene11_0_0, "_0", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.Default);
        SegmentCommitInfo commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
        sis.Add(commitInfo);
        info = new SegmentInfo(dir, Version.Lucene11_0_0, Version.Lucene11_0_0, "_1", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.Default);
        commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
        sis.Add(commitInfo);
        sis.Commit(dir);
        byte[] commitInfoId0 = sis.Info(0).GetId();
        byte[] commitInfoId1 = sis.Info(1).GetId();
        sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(Version.Lucene11_0_0, sis.GetMinSegmentLuceneVersion());
        AssertEquals(Version.Latest, sis.GetCommitLuceneVersion());
        AssertEquals(StringHelper.IdToString(commitInfoId0), StringHelper.IdToString(sis.Info(0).GetId()));
        AssertEquals(StringHelper.IdToString(commitInfoId1), StringHelper.IdToString(sis.Info(1).GetId()));
        dir.Dispose();
    }

    /// <summary>
    /// Test toString method
    /// </summary>
    public virtual void TestToString()
    {
        SegmentInfo si;
        Directory dir = NewDirectory();
        Codec codec = Codec.GetDefault();
        // diagnostics map
        Dictionary<string, string> diagnostics = Map.Of("key1", "value1", "key2", "value2");
        // attributes map
        Dictionary<string, string> attributes = Map.Of("akey1", "value1", "akey2", "value2");
        // diagnostics X, attributes X
        si = new SegmentInfo(dir, Version.Latest, Version.Latest, "TEST", 10000, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), new Dictionary<string, string>(), Sort.Indexorder);
        AssertEquals("TEST(" + Version.Latest.ToString() + ")" + ":C10000" + ":[indexSort=<doc>]", si.ToStringVerbose());
        AssertEquals("TEST(" + Version.Latest.ToString() + ")" + ":C10000", si.ToString());
        // diagnostics O, attributes X
        si = new SegmentInfo(dir, Version.Latest, Version.Latest, "TEST", 10000, false, false, codec, diagnostics, StringHelper.RandomId(), new Dictionary<string, string>(), Sort.Indexorder);
        AssertEquals("TEST(" + Version.Latest.ToString() + ")" + ":C10000" + ":[indexSort=<doc>]" + ":[diagnostics=" + diagnostics.MapToString() + "]", si.ToStringVerbose());
        AssertEquals("TEST(" + Version.Latest.ToString() + ")" + ":C10000", si.ToString());
        // diagnostics X, attributes O
        si = new SegmentInfo(dir, Version.Latest, Version.Latest, "TEST", 10000, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), attributes, Sort.Indexorder);
        AssertEquals("TEST(" + Version.Latest.ToString() + ")" + ":C10000" + ":[indexSort=<doc>]" + ":[attributes=" + attributes.MapToString() + "]", si.ToStringVerbose());
        AssertEquals("TEST(" + Version.Latest.ToString() + ")" + ":C10000", si.ToString());
        // diagnostics O, attributes O
        si = new SegmentInfo(dir, Version.Latest, Version.Latest, "TEST", 10000, false, false, codec, diagnostics, StringHelper.RandomId(), attributes, Sort.Indexorder);
        AssertEquals("TEST(" + Version.Latest.ToString() + ")" + ":C10000" + ":[indexSort=<doc>]" + ":[diagnostics=" + diagnostics.MapToString() + "]" + ":[attributes=" + attributes.MapToString() + "]", si.ToStringVerbose());
        AssertEquals("TEST(" + Version.Latest.ToString() + ")" + ":C10000", si.ToString());
        dir.Dispose();
    }

    public virtual void TestIDChangesOnAdvance()
    {
        using (BaseDirectoryWrapper dir = NewDirectory())
        {
            dir.SetCheckIndexOnClose(false);
            byte[] id = StringHelper.RandomId();
            SegmentInfo info = new SegmentInfo(dir, Version.Lucene10_0_0, Version.Lucene10_0_0, "_0", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), null);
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
        SegmentInfos sis = new SegmentInfos(Version.Latest.major);
        SegmentInfo info = new SegmentInfo(dir, Version.Latest, Version.Latest, "_0", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.Default);
        SegmentCommitInfo commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
        sis.Add(commitInfo);
        info = new SegmentInfo(dir, Version.Latest, Version.Latest, "_1", 1, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.Default);
        commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
        sis.Add(commitInfo);
        sis.Commit(dir);
        BaseDirectoryWrapper corruptDir = NewDirectory();
        corruptDir.SetCheckIndexOnClose(false);
        bool corrupt = false;
        foreach (string file in dir.ListAll())
        {
            if (file.StartsWith(IndexFileNames.Segments))
            {
                using (IndexInput @in = dir.OpenInput(file, IOContext.Readonce))
                using (IndexOutput @out = corruptDir.CreateOutput(file, IOContext.Default))
                {
                    long corruptIndex = TestUtil.NextLong(Random(), 0, @in.Length() - 1);
                    @out.CopyBytes(@in, corruptIndex);
                    int b = (int)(uint)@in.ReadByte() + TestUtil.NextInt(Random(), 0x01, 0xff);
                    @out.WriteByte((byte)b);
                    @out.CopyBytes(@in, @in.Length() - @in.GetFilePointer());
                }

                try
                {
                    using (IndexInput @in = corruptDir.OpenInput(file, IOContext.Readonce))
                    {
                        CodecUtil.ChecksumEntireFile(@in);
                        if (Verbose)
                        {
                            JavaSystem.Out.Println("TEST: Altering the file did not update the checksum, aborting...");
                        }

                        return;
                    }
                }
                catch (CorruptIndexException)
                {
                }

                corrupt = true;
            }
            else if (ExtrasFS.IsExtra(file) == false)
            {
                corruptDir.CopyFrom(dir, file, file, IOContext.Default);
            }
        }

        AssertTrue("No segments file found", corrupt);
        ExpectThrowsAnyOf<Exception>(Arrays.AsList(typeof(CorruptIndexException), typeof(IndexFormatTooOldException), typeof(IndexFormatTooNewException)), () => SegmentInfos.ReadLatestCommit(corruptDir));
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
            SegmentInfo info = new SegmentInfo(dir, Version.Latest, Version.Latest, "_0", 1, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), null);
            info.SetFiles(Collections.EmptySet<string>());
            codec.SegmentInfoFormat().Write(dir, info, IOContext.Default);
            SegmentCommitInfo commitInfo = new SegmentCommitInfo(info, 0, 0, -1, -1, -1, StringHelper.RandomId());
            commitInfo.SetDocValuesOverlay(0, 1, new long[] { 2 });
            SegmentInfos sis = new SegmentInfos(Version.Latest.major);
            sis.Add(commitInfo);
            sis.Commit(dir);

            byte[] bytes;
            using (IndexInput @in = dir.OpenInput(sis.GetSegmentsFileName(), IOContext.Readonce))
            {
                bytes = new byte[MathUtils.ToIntExact(@in.Length())];
                @in.ReadBytes(bytes, 0, bytes.Length);
            }
            // The delta count is followed by one delta, the empty commit user data and the footer.
            int pos = bytes.Length - CodecUtil.FooterLength() - 1 - sizeof(long) - sizeof(int);
            AssertEquals(1, (int)BitUtil.VhBeInt.Get(bytes, pos));
            BitUtil.VhBeInt.Set(bytes, pos, int.MaxValue);

            ChecksumIndexInput corrupt = new BufferedChecksumIndexInput(new ByteBuffersIndexInput(new ByteBuffersDataInput(ListUtils.Of(ByteBuffer.Wrap(bytes))), "corrupt"));
            CorruptIndexException e = ExpectThrows<CorruptIndexException>(typeof(CorruptIndexException), () => SegmentInfos.ReadCommit(dir, corrupt, sis.GetGeneration()));
            // The checksum failure is thrown, with the delta count check suppressed.
            AssertTrue(Arrays.Stream(e.GetSuppressed()).AnyMatch(t => t.GetMessage().Contains("doc-values overlay delta count")));
        }
    }

    /// <summary>
    /// Test addDiagnostics method
    /// </summary>
    public virtual void TestAddDiagnostics()
    {
        SegmentInfo si;
        Directory dir = NewDirectory();
        Codec codec = Codec.GetDefault();
        // diagnostics map
        Dictionary<string, string> diagnostics = Map.Of("key1", "value1", "key2", "value2");
        // adds an additional key/value pair
        si = new SegmentInfo(dir, Version.Latest, Version.Latest, "TEST", 10000, false, false, codec, diagnostics, StringHelper.RandomId(), new Dictionary<string, string>(), Sort.Indexorder);
        si.AddDiagnostics(Map.Of("key3", "value3"));
        AssertEquals(Map.Of("key1", "value1", "key2", "value2", "key3", "value3"), si.GetDiagnostics());
        // modifies an existing key/value pair
        si = new SegmentInfo(dir, Version.Latest, Version.Latest, "TEST", 10000, false, false, codec, diagnostics, StringHelper.RandomId(), new Dictionary<string, string>(), Sort.Indexorder);
        si.AddDiagnostics(Map.Of("key2", "foo"));
        AssertEquals(Map.Of("key1", "value1", "key2", "foo"), si.GetDiagnostics());
        dir.Dispose();
    }
}
