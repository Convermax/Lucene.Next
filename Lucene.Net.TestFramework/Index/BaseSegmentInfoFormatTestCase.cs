using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Store;
using static Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Index;
public abstract class BaseSegmentInfoFormatTestCase : BaseIndexFileFormatTestCase
{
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap(), id, Collections.EmptyMap(), null);
        info.SetFiles(Collections.EmptySet());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        Org.Apache.Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        AssertEquals(info.Files(), info2.Files());
        dir.Dispose();
    }

    public virtual void TestHasBlocks()
    {
        AssumeTrue("test requires a codec that can read/write hasBlocks", SupportsHasBlocks());
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, Random().NextBoolean(), codec, Collections.EmptyMap(), id, Collections.EmptyMap(), null);
        info.SetFiles(Collections.EmptySet());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        Org.Apache.Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        AssertEquals(info.GetHasBlocks(), info2.GetHasBlocks());
        dir.Dispose();
    }

    /// <summary>
    /// Tests SI writer adds itself to files...
    /// </summary>
    public virtual void TestAddsSelfToFiles()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap(), id, Collections.EmptyMap(), null);
        HashSet<string> originalFiles = Collections.Singleton("_123.a");
        info.SetFiles(originalFiles);
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        HashSet<string> modifiedFiles = info.Files();
        AssertTrue(modifiedFiles.ContainsAll(originalFiles));
        AssertTrue("did you forget to add yourself to files()", modifiedFiles.Count > originalFiles.Count);
        Org.Apache.Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        AssertEquals(info.Files(), info2.Files());
        // files set should be immutable
        ExpectThrows(typeof(NotSupportedException), (() =>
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Dictionary<string, string> diagnostics = new Dictionary();
        diagnostics.Put("key1", "value1");
        diagnostics.Put("key2", "value2");
        Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, diagnostics, id, Collections.EmptyMap(), null);
        info.SetFiles(Collections.EmptySet());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        Org.Apache.Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        AssertEquals(diagnostics, info2.GetDiagnostics());
        // diagnostics map should be immutable
        ExpectThrows(typeof(NotSupportedException), (() =>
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Dictionary<string, string> attributes = new Dictionary();
        attributes.Put("key1", "value1");
        attributes.Put("key2", "value2");
        Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap(), id, attributes, null);
        info.SetFiles(Collections.EmptySet());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        Org.Apache.Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        AssertEquals(attributes, info2.GetAttributes());
        // attributes map should be immutable
        ExpectThrows(typeof(NotSupportedException), (() =>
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        byte[] id = StringHelper.RandomId();
        Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap(), id, Collections.EmptyMap(), null);
        info.SetFiles(Collections.EmptySet());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        Org.Apache.Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        AssertArrayEquals(id, info2.GetId());
        dir.Dispose();
    }

    /// <summary>
    /// Test versions
    /// </summary>
    public virtual void TestVersions()
    {
        Codec codec = GetCodec();
        foreach (Org.Apache.Lucene.Util.Version v in GetVersions())
        {
            foreach (Org.Apache.Lucene.Util.Version minV in new Org.Apache.Lucene.Util.Version[]
            {
                v,
                null
            }

            )
            {
                Org.Apache.Lucene.Store.Directory dir = NewDirectory();
                byte[] id = StringHelper.RandomId();
                Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, v, minV, "_123", 1, false, false, codec, Collections.EmptyMap(), id, Collections.EmptyMap(), null);
                info.SetFiles(Collections.EmptySet());
                codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
                Org.Apache.Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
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
        SortField sortField;
        switch (Random().NextInt(10))
        {
            case 0:
                sortField = new SortField(TestUtil.RandomSimpleString(Random()), SortField.Type.INT, reversed);
                if (Random().NextBoolean())
                {
                    sortField.SetMissingValue(Random().NextInt());
                }

                break;
            case 1:
                sortField = new SortedNumericSortField(TestUtil.RandomSimpleString(Random()), SortField.Type.INT, reversed);
                if (Random().NextBoolean())
                {
                    sortField.SetMissingValue(Random().NextInt());
                }

                break;
            case 2:
                sortField = new SortField(TestUtil.RandomSimpleString(Random()), SortField.Type.LONG, reversed);
                if (Random().NextBoolean())
                {
                    sortField.SetMissingValue(Random().NextLong());
                }

                break;
            case 3:
                sortField = new SortedNumericSortField(TestUtil.RandomSimpleString(Random()), SortField.Type.LONG, reversed);
                if (Random().NextBoolean())
                {
                    sortField.SetMissingValue(Random().NextLong());
                }

                break;
            case 4:
                sortField = new SortField(TestUtil.RandomSimpleString(Random()), SortField.Type.FLOAT, reversed);
                if (Random().NextBoolean())
                {
                    sortField.SetMissingValue(Random().NextFloat());
                }

                break;
            case 5:
                sortField = new SortedNumericSortField(TestUtil.RandomSimpleString(Random()), SortField.Type.FLOAT, reversed);
                if (Random().NextBoolean())
                {
                    sortField.SetMissingValue(Random().NextFloat());
                }

                break;
            case 6:
                sortField = new SortField(TestUtil.RandomSimpleString(Random()), SortField.Type.DOUBLE, reversed);
                if (Random().NextBoolean())
                {
                    sortField.SetMissingValue(Random().NextDouble());
                }

                break;
            case 7:
                sortField = new SortedNumericSortField(TestUtil.RandomSimpleString(Random()), SortField.Type.DOUBLE, reversed);
                if (Random().NextBoolean())
                {
                    sortField.SetMissingValue(Random().NextDouble());
                }

                break;
            case 8:
                sortField = new SortField(TestUtil.RandomSimpleString(Random()), SortField.Type.STRING, reversed);
                if (Random().NextBoolean())
                {
                    sortField.SetMissingValue(SortField.STRING_LAST);
                }

                break;
            case 9:
                sortField = new SortedSetSortField(TestUtil.RandomSimpleString(Random()), reversed);
                if (Random().NextBoolean())
                {
                    sortField.SetMissingValue(SortField.STRING_LAST);
                }

                break;
            default:
                sortField = null;
                Fail();
                break;
        }

        return sortField;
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

                if (SupportsHasBlocks())
                {
                    sort = new Sort(sortFields);
                }
                else
                {
                    sort = new Sort(sortFields);
                }
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Codec codec = GetCodec();
            byte[] id = StringHelper.RandomId();
            Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap(), id, Collections.EmptyMap(), sort);
            info.SetFiles(Collections.EmptySet());
            codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
            Org.Apache.Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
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
        Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure fail = new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure();
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(fail);
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap(), id, Collections.EmptyMap(), null);
        info.SetFiles(Collections.EmptySet());
        fail.SetDoFail();
        ExpectThrows(typeof(FakeIOException), (() =>
        {
            codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        }));
        fail.ClearDoFail();
        dir.Dispose();
    }

    private sealed class AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure : Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail && CallStackContainsAnyOf("createOutput"))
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
        Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure fail = new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure1();
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(fail);
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap(), id, Collections.EmptyMap(), null);
        info.SetFiles(Collections.EmptySet());
        fail.SetDoFail();
        ExpectThrows(typeof(FakeIOException), (() =>
        {
            codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        }));
        fail.ClearDoFail();
        dir.Dispose();
    }

    private sealed class AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure1 : Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail && CallStackContainsAnyOf("close"))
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
        Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure fail = new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure2();
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(fail);
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap(), id, Collections.EmptyMap(), null);
        info.SetFiles(Collections.EmptySet());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        fail.SetDoFail();
        ExpectThrows(typeof(FakeIOException), (() =>
        {
            codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        }));
        fail.ClearDoFail();
        dir.Dispose();
    }

    private sealed class AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure2 : Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail && CallStackContainsAnyOf("openInput"))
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
        Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure fail = new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure3();
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(fail);
        Codec codec = GetCodec();
        byte[] id = StringHelper.RandomId();
        Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, GetVersions()[0], GetVersions()[0], "_123", 1, false, false, codec, Collections.EmptyMap(), id, Collections.EmptyMap(), null);
        info.SetFiles(Collections.EmptySet());
        codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
        fail.SetDoFail();
        ExpectThrows(typeof(FakeIOException), (() =>
        {
            codec.SegmentInfoFormat().Read(dir, "_123", id, IOContext.DEFAULT);
        }));
        fail.ClearDoFail();
        dir.Dispose();
    }

    private sealed class AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure3 : Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFail && CallStackContainsAnyOf("close"))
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
        Org.Apache.Lucene.Util.Version[] versions = GetVersions();
        for (int i = 0; i < 10; i++)
        {
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            Org.Apache.Lucene.Util.Version version = versions[Random().NextInt(versions.Length)];
            long randomSegmentIndex = Math.Abs(Random().NextLong());
            string name = "_" + Convert.ToString(randomSegmentIndex != long.MinValue ? randomSegmentIndex : Random().NextInt(int.MaxValue), Character.MAX_RADIX);
            int docCount = TestUtil.NextInt(Random(), 1, IndexWriter.MAX_DOCS);
            bool isCompoundFile = Random().NextBoolean();
            HashSet<string> files = new HashSet();
            int numFiles = Random().NextInt(10);
            for (int j = 0; j < numFiles; j++)
            {
                string file = IndexFileNames.SegmentFileName(name, "", Convert.ToString(j));
                files.Add(file);
                dir.CreateOutput(file, IOContext.DEFAULT).Dispose();
            }

            Dictionary<string, string> diagnostics = new Dictionary();
            int numDiags = Random().NextInt(10);
            for (int j = 0; j < numDiags; j++)
            {
                diagnostics.Put(TestUtil.RandomUnicodeString(Random()), TestUtil.RandomUnicodeString(Random()));
            }

            byte[] id = new byte[StringHelper.ID_LENGTH];
            Random().NextBytes(id);
            Dictionary<string, string> attributes = new Dictionary();
            int numAttributes = Random().NextInt(10);
            for (int j = 0; j < numAttributes; j++)
            {
                attributes.Put(TestUtil.RandomUnicodeString(Random()), TestUtil.RandomUnicodeString(Random()));
            }

            Org.Apache.Lucene.Index.SegmentInfo info = new Org.Apache.Lucene.Index.SegmentInfo(dir, version, null, name, docCount, isCompoundFile, false, codec, diagnostics, id, attributes, null);
            info.SetFiles(files);
            codec.SegmentInfoFormat().Write(dir, info, IOContext.DEFAULT);
            Org.Apache.Lucene.Index.SegmentInfo info2 = codec.SegmentInfoFormat().Read(dir, name, id, IOContext.DEFAULT);
            AssertEquals(info, info2);
            dir.Dispose();
        }
    }

    protected void AssertEquals(Org.Apache.Lucene.Index.SegmentInfo expected, Org.Apache.Lucene.Index.SegmentInfo actual)
    {
        AssertSame(expected.dir, actual.dir);
        AssertEquals(expected.name, actual.name);
        AssertEquals(expected.Files(), actual.Files());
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
    protected abstract Org.Apache.Lucene.Util.Version[] GetVersions();
    protected override void AddRandomFields(Org.Apache.Lucene.Document.Document doc)
    {
        doc.Add(new StoredField("foobar", TestUtil.RandomSimpleString(Random())));
    }
}