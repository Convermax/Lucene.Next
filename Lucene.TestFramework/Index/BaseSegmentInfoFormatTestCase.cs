using Lucene.Codecs;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Store;
using static Lucene.Tests.Store.MockDirectoryWrapper;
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
using Failure = Lucene.Tests.Store.MockDirectoryWrapper.Failure;


namespace Lucene.Tests.Index;
public abstract class BaseSegmentInfoFormatTestCase : BaseIndexFileFormatTestCase
{
    public BaseSegmentInfoFormatTestCase(ITestOutputHelper? helper = default) : base(helper)
    {
    }
    /// <summary>
    /// Whether this format records min versions.
    /// </summary>
    protected virtual bool SupportsMinVersion()
    {
        return true;
    }

    /// <summary>
    /// Test files map
    /// </summary>
    public virtual void TestFiles()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        AssertEquals(info.Files(), info2.Files());
        dir.Dispose();
    }

    public virtual void TestHasBlocks()
    {
        AssumeTrue("test requires a codec that can read/write hasBlocks", SupportsHasBlocks());
        Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, Random().NextBoolean(), codec, Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        AssertEquals(info.GetHasBlocks(), info2.GetHasBlocks());
        dir.Dispose();
    }

    /// <summary>
    /// Tests SI writer adds itself to files...
    /// </summary>
    public virtual void TestAddsSelfToFiles()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        ISet<string> originalFiles = Collections.Singleton("_123.a");
        info.SetFiles(originalFiles);
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        ISet<string> modifiedFiles = info.Files();
        AssertTrue(modifiedFiles.ContainsAll(originalFiles));
        AssertTrue("did you forget to add yourself to files()", modifiedFiles.Count > originalFiles.Count);
        Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        AssertEquals(info.Files(), info2.Files());
        // files set should be immutable
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
        {
            info2.Files().Add("bogus");
        }));
        dir.Dispose();
    }

    /// <summary>
    /// Test diagnostics map
    /// </summary>
    public virtual void TestDiagnostics()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Dictionary<string, string> diagnostics = new Dictionary<string, string>();
        diagnostics.Put("key1", "value1");
        diagnostics.Put("key2", "value2");
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, diagnostics, id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        AssertEquals(diagnostics, info2.GetDiagnostics());
        // diagnostics map should be immutable
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
        {
            info2.GetDiagnostics().Put("bogus", "bogus");
        }));
        dir.Dispose();
    }

    /// <summary>
    /// Test attributes map
    /// </summary>
    public virtual void TestAttributes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Dictionary<string, string> attributes = new Dictionary<string, string>();
        attributes.Put("key1", "value1");
        attributes.Put("key2", "value2");
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap<string, string>(), id, attributes, null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        AssertEquals(attributes, info2.GetAttributes());
        // attributes map should be immutable
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
        {
            info2.GetAttributes().Put("bogus", "bogus");
        }));
        dir.Dispose();
    }

    /// <summary>
    /// Test unique ID
    /// </summary>
    public virtual void TestUniqueID()
    {
        Codec codec = GetCodec();
        Lucene.Store.Directory dir = NewDirectory();
        byte[] id = StringHelper.RandomId();
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        AssertArrayEquals(id, info2.GetId());
        dir.Dispose();
    }

    /// <summary>
    /// Test versions
    /// </summary>
    public virtual void TestVersions()
    {
        Codec codec = GetCodec();
        foreach (Lucene.Util.Version v in GetVersions())
        {
            foreach (Lucene.Util.Version minV in new Lucene.Util.Version[]
            {
                v,
                null
            }

            )
            {
                Lucene.Store.Directory dir = NewDirectory();
                byte[] id = StringHelper.RandomId();
                Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, v, minV, "_123", 1, false, false, codec, Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
                info.SetFiles(Collections.EmptySet<string>());
                codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
                Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
                AssertEquals(info2.GetVersion(), v);
                if (SupportsMinVersion())
                {
                    AssertEquals(info2.GetMinVersion(), minV);
                }
                else
                {
                    AssertEquals(info2.GetMinVersion(), null);
                }

                dir.Dispose();
            }
        }
    }

    protected virtual bool SupportsIndexSort()
    {
        return true;
    }

    protected virtual bool SupportsHasBlocks()
    {
        return true;
    }

    private SortField RandomIndexSortField()
    {
        bool reversed = Random().NextBoolean();
        return Random().NextInt(10) switch
        {
            0 => new SortField(TestUtil.RandomSimpleString(Random()), SortField.Type.INT, reversed, Random().NextBoolean() ? Random().NextInt() : null),
            1 => new SortedNumericSortField(TestUtil.RandomSimpleString(Random()), SortField.Type.INT, reversed, SortedNumericSelector.Type.MIN, Random().NextBoolean() ? Random().NextInt() : null),
            2 => new SortField(TestUtil.RandomSimpleString(Random()), SortField.Type.LONG, reversed, Random().NextBoolean() ? Random().NextLong() : null),
            3 => new SortedNumericSortField(TestUtil.RandomSimpleString(Random()), SortField.Type.LONG, reversed, SortedNumericSelector.Type.MIN, Random().NextBoolean() ? Random().NextLong() : null),
            4 => new SortField(TestUtil.RandomSimpleString(Random()), SortField.Type.FLOAT, reversed, Random().NextBoolean() ? Random().NextFloat() : null),
            5 => new SortedNumericSortField(TestUtil.RandomSimpleString(Random()), SortField.Type.FLOAT, reversed, SortedNumericSelector.Type.MIN, Random().NextBoolean() ? Random().NextFloat() : null),
            6 => new SortField(TestUtil.RandomSimpleString(Random()), SortField.Type.DOUBLE, reversed, Random().NextBoolean() ? Random().NextDouble() : null),
            7 => new SortedNumericSortField(TestUtil.RandomSimpleString(Random()), SortField.Type.DOUBLE, reversed, SortedNumericSelector.Type.MIN, Random().NextBoolean() ? Random().NextDouble() : null),
            8 => new SortField(TestUtil.RandomSimpleString(Random()), SortField.Type.STRING, reversed, Random().NextBoolean() ? SortField.STRING_LAST : null),
            9 => new SortedSetSortField(TestUtil.RandomSimpleString(Random()), reversed, SortedSetSelector.Type.MIN, Random().NextBoolean() ? SortField.STRING_LAST : null),
            _ => ((Func<SortField>)(() =>
            {
                Fail();
                return null;
            }))()};
    }

    /// <summary>
    /// Test sort
    /// </summary>
    public virtual void TestSort()
    {
        AssumeTrue("test requires a codec that can read/write index sort", SupportsIndexSort());
        int iters = AtLeast(5);
        for (int i = 0; i < iters; ++i)
        {
            Sort sort;
            if (i == 0)
            {
                sort = null;
            }
            else
            {
                int numSortFields = TestUtil.NextInt(Random(), 1, 3);
                SortField[] sortFields = new SortField[numSortFields];
                for (int j = 0; j < numSortFields; ++j)
                {
                    sortFields[j] = RandomIndexSortField();
                }

                sort = new Sort(sortFields);
            }

            Lucene.Store.Directory dir = NewDirectory();
            Codec codec = GetCodec();
            byte[] id = StringHelper.RandomId();
            Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), sort);
            info.SetFiles(Collections.EmptySet<string>());
            codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
            Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
            AssertEquals(sort, info2.GetIndexSort());
            dir.Dispose();
        }
    }

    /// <summary>
    /// Test segment infos write that hits exception immediately on open. make sure we get our
    /// exception back, no file handle leaks, etc.
    /// </summary>
    public virtual void TestExceptionOnCreateOutput()
    {
        Failure fail = new AnonymousFailure();
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(fail);
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        fail.SetDoFail();
        ExpectThrows<FakeIOException>(typeof(FakeIOException), (() =>
        {
            codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        }));
        fail.ClearDoFail();
        dir.Dispose();
    }

    private sealed class AnonymousFailure : Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail && CallStackContainsAnyOf("CreateOutput"))
            {
                throw new FakeIOException();
            }
        }
    }

    /// <summary>
    /// Test segment infos write that hits exception on close. make sure we get our exception back, no
    /// file handle leaks, etc.
    /// </summary>
    public virtual void TestExceptionOnCloseOutput()
    {
        Failure fail = new AnonymousFailure1();
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(fail);
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        fail.SetDoFail();
        ExpectThrows<FakeIOException>(typeof(FakeIOException), (() =>
        {
            codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        }));
        fail.ClearDoFail();
        dir.Dispose();
    }

    private sealed class AnonymousFailure1 : Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail && CallStackContainsAnyOf("Dispose"))
            {
                throw new FakeIOException();
            }
        }
    }

    /// <summary>
    /// Test segment infos read that hits exception immediately on open. make sure we get our exception
    /// back, no file handle leaks, etc.
    /// </summary>
    public virtual void TestExceptionOnOpenInput()
    {
        Failure fail = new AnonymousFailure2();
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(fail);
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        fail.SetDoFail();
        ExpectThrows<FakeIOException>(typeof(FakeIOException), (() =>
        {
            codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        }));
        fail.ClearDoFail();
        dir.Dispose();
    }

    private sealed class AnonymousFailure2 : Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail && CallStackContainsAnyOf("OpenInput"))
            {
                throw new FakeIOException();
            }
        }
    }

    /// <summary>
    /// Test segment infos read that hits exception on close make sure we get our exception back, no
    /// file handle leaks, etc.
    /// </summary>
    public virtual void TestExceptionOnCloseInput()
    {
        Failure fail = new AnonymousFailure3();
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(fail);
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap<string, string>(), id, Collections.EmptyMap<string, string>(), null);
        info.SetFiles(Collections.EmptySet<string>());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        fail.SetDoFail();
        ExpectThrows<FakeIOException>(typeof(FakeIOException), (() =>
        {
            codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        }));
        fail.ClearDoFail();
        dir.Dispose();
    }

    private sealed class AnonymousFailure3 : Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail && CallStackContainsAnyOf("Dispose"))
            {
                throw new FakeIOException();
            }
        }
    }

    /// <summary>
    /// Sets some otherwise hard-to-test properties: random segment names, ID values, document count,
    /// etc and round-trips
    /// </summary>
    public virtual void TestRandom()
    {
        Codec codec = GetCodec();
        Lucene.Util.Version[] versions = GetVersions();
        for (int i = 0; i < 10; i++)
        {
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Util.Version version = versions[Random().NextInt(versions.Length)];
            long randomSegmentIndex = Math.Abs(Random().NextLong());
            string name = "_" + LongUtils.ToString(randomSegmentIndex != long.MinValue ? randomSegmentIndex : Random().NextInt(int.MaxValue), Character.MaxRadix);
            int docCount = TestUtil.NextInt(Random(), 1, IndexWriter.MAX_DOCS);
            bool isCompoundFile = Random().NextBoolean();
            HashSet<string> files = new HashSet<string>();
            int numFiles = Random().NextInt(10);
            for (int j = 0; j < numFiles; j++)
            {
                string file = IndexFileNames.SegmentFileName(name, "", Convert.ToString(j));
                files.Add(file);
                dir.CreateOutput(file, IOContext.DEFAULT).Dispose();
            }

            Dictionary<string, string> diagnostics = new Dictionary<string, string>();
            int numDiags = Random().NextInt(10);
            for (int j = 0; j < numDiags; j++)
            {
                diagnostics.Put(TestUtil.RandomUnicodeString(Random()), TestUtil.RandomUnicodeString(Random()));
            }

            byte[] id = new byte[StringHelper.ID_LENGTH];
            Random().NextBytes(id);
            Dictionary<string, string> attributes = new Dictionary<string, string>();
            int numAttributes = Random().NextInt(10);
            for (int j = 0; j < numAttributes; j++)
            {
                attributes.Put(TestUtil.RandomUnicodeString(Random()), TestUtil.RandomUnicodeString(Random()));
            }

            Lucene.Index.SegmentInfo info = new Lucene.Index.SegmentInfo(dir, version, null, name, docCount, isCompoundFile, false, codec, diagnostics, id, attributes, null);
            info.SetFiles(files);
            codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
            Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, name, id, IOContext.DEFAULT);
            AssertEquals(info, info2);
            dir.Dispose();
        }
    }

    protected void AssertEquals(Lucene.Index.SegmentInfo expected, Lucene.Index.SegmentInfo actual)
    {
        AssertSame(expected.dir, actual.dir);
        AssertEquals(expected.name, actual.name);
        AssertEquals(expected.Files(), actual.Files());
        // we don't assert this, because SI format has nothing to do with it... set by SIS
        // assertSame(expected.getCodec(), actual.getCodec());
        AssertEquals(expected.GetDiagnostics(), actual.GetDiagnostics());
        AssertEquals(expected.MaxDoc(), actual.MaxDoc());
        AssertArrayEquals(expected.GetId(), actual.GetId());
        AssertEquals(expected.GetUseCompoundFile(), actual.GetUseCompoundFile());
        AssertEquals(expected.GetVersion(), actual.GetVersion());
        AssertEquals(expected.GetAttributes(), actual.GetAttributes());
    }

    /// <summary>
    /// Returns the versions this SI should test
    /// </summary>
    protected abstract Lucene.Util.Version[] GetVersions();
    protected override void AddRandomFields(Lucene.Document.Document doc)
    {
        doc.Add(new StoredField("foobar", TestUtil.RandomSimpleString(Random())));
    }
}