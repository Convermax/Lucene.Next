using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Internal.Tests;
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
public abstract class BaseFieldInfoFormatTestCase : BaseIndexFileFormatTestCase
{
    private static readonly IndexPackageAccess INDEX_PACKAGE_ACCESS = TestSecrets.GetIndexPackageAccess();
    /// <summary>
    /// Override and return {@code false} if the format does not support setting doc values skip index.
    /// </summary>
    protected virtual bool SupportDocValuesSkipIndex()
    {
        return true;
    }

    /// <summary>
    /// Test field infos read/write with a single field
    /// </summary>
    public virtual void TestOneField()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        Org.Apache.Lucene.Index.SegmentInfo segmentInfo = NewSegmentInfo(dir, "_123");
        FieldInfo fi = CreateFieldInfo();
        AddAttributes(fi);
        FieldInfos infos = INDEX_PACKAGE_ACCESS.NewFieldInfosBuilder(null, null).Add(fi).Finish();
        codec.FieldInfosFormat().Write(dir, segmentInfo, "", infos, IOContext.DEFAULT);
        FieldInfos infos2 = codec.FieldInfosFormat().Read(dir, segmentInfo, "", IOContext.DEFAULT);
        AssertEquals(1, infos2.Count);
        AssertNotNull(infos2.FieldInfo("field"));
        AssertTrue(infos2.FieldInfo("field").GetIndexOptions() != IndexOptions.NONE);
        AssertFalse(infos2.FieldInfo("field").GetDocValuesType() != DocValuesType.NONE);
        AssertFalse(infos2.FieldInfo("field").OmitsNorms());
        AssertFalse(infos2.FieldInfo("field").HasPayloads());
        AssertFalse(infos2.FieldInfo("field").HasTermVectors());
        AssertEquals(0, infos2.FieldInfo("field").GetPointDimensionCount());
        AssertEquals(0, infos2.FieldInfo("field").GetVectorDimension());
        AssertFalse(infos2.FieldInfo("field").IsSoftDeletesField());
        dir.Dispose();
    }

    /// <summary>
    /// Test field infos attributes coming back are not mutable
    /// </summary>
    public virtual void TestImmutableAttributes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        Org.Apache.Lucene.Index.SegmentInfo segmentInfo = NewSegmentInfo(dir, "_123");
        FieldInfo fi = CreateFieldInfo();
        AddAttributes(fi);
        fi.PutAttribute("foo", "bar");
        fi.PutAttribute("bar", "baz");
        FieldInfos infos = INDEX_PACKAGE_ACCESS.NewFieldInfosBuilder(null, null).Add(fi).Finish();
        codec.FieldInfosFormat().Write(dir, segmentInfo, "", infos, IOContext.DEFAULT);
        FieldInfos infos2 = codec.FieldInfosFormat().Read(dir, segmentInfo, "", IOContext.DEFAULT);
        AssertEquals(1, infos2.Count);
        AssertNotNull(infos2.FieldInfo("field"));
        Dictionary<string, string> attributes = infos2.FieldInfo("field").Attributes();
        // shouldn't be able to modify attributes
        ExpectThrows(typeof(NotSupportedException), (() =>
        {
            attributes.Put("bogus", "bogus");
        }));
        dir.Dispose();
    }

    /// <summary>
    /// Test field infos write that hits exception immediately on open. make sure we get our exception
    /// back, no file handle leaks, etc.
    /// </summary>
    public virtual void TestExceptionOnCreateOutput()
    {
        Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure fail = new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure();
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(fail);
        Codec codec = GetCodec();
        Org.Apache.Lucene.Index.SegmentInfo segmentInfo = NewSegmentInfo(dir, "_123");
        FieldInfo fi = CreateFieldInfo();
        AddAttributes(fi);
        FieldInfos infos = INDEX_PACKAGE_ACCESS.NewFieldInfosBuilder(null, null).Add(fi).Finish();
        fail.SetDoFail();
        ExpectThrows(typeof(FakeIOException), (() =>
        {
            codec.FieldInfosFormat().Write(dir, segmentInfo, "", infos, IOContext.DEFAULT);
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
    /// Test field infos write that hits exception on close. make sure we get our exception back, no
    /// file handle leaks, etc.
    /// </summary>
    public virtual void TestExceptionOnCloseOutput()
    {
        Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure fail = new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure1();
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(fail);
        Codec codec = GetCodec();
        Org.Apache.Lucene.Index.SegmentInfo segmentInfo = NewSegmentInfo(dir, "_123");
        FieldInfo fi = CreateFieldInfo();
        AddAttributes(fi);
        FieldInfos infos = INDEX_PACKAGE_ACCESS.NewFieldInfosBuilder(null, null).Add(fi).Finish();
        fail.SetDoFail();
        ExpectThrows(typeof(FakeIOException), (() =>
        {
            codec.FieldInfosFormat().Write(dir, segmentInfo, "", infos, IOContext.DEFAULT);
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
    /// Test field infos read that hits exception immediately on open. make sure we get our exception
    /// back, no file handle leaks, etc.
    /// </summary>
    public virtual void TestExceptionOnOpenInput()
    {
        Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure fail = new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure2();
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(fail);
        Codec codec = GetCodec();
        Org.Apache.Lucene.Index.SegmentInfo segmentInfo = NewSegmentInfo(dir, "_123");
        FieldInfo fi = CreateFieldInfo();
        AddAttributes(fi);
        FieldInfos infos = INDEX_PACKAGE_ACCESS.NewFieldInfosBuilder(null, null).Add(fi).Finish();
        codec.FieldInfosFormat().Write(dir, segmentInfo, "", infos, IOContext.DEFAULT);
        fail.SetDoFail();
        ExpectThrows(typeof(FakeIOException), (() =>
        {
            codec.FieldInfosFormat().Read(dir, segmentInfo, "", IOContext.DEFAULT);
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
    /// Test field infos read that hits exception on close. make sure we get our exception back, no
    /// file handle leaks, etc.
    /// </summary>
    public virtual void TestExceptionOnCloseInput()
    {
        Org.Apache.Lucene.Tests.Store.MockDirectoryWrapper.Failure fail = new AnonymousOrgApacheLuceneTestsStoreMockDirectoryWrapperFailure3();
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(fail);
        Codec codec = GetCodec();
        Org.Apache.Lucene.Index.SegmentInfo segmentInfo = NewSegmentInfo(dir, "_123");
        FieldInfo fi = CreateFieldInfo();
        AddAttributes(fi);
        FieldInfos infos = INDEX_PACKAGE_ACCESS.NewFieldInfosBuilder(null, null).Add(fi).Finish();
        codec.FieldInfosFormat().Write(dir, segmentInfo, "", infos, IOContext.DEFAULT);
        fail.SetDoFail();
        ExpectThrows(typeof(FakeIOException), (() =>
        {
            codec.FieldInfosFormat().Read(dir, segmentInfo, "", IOContext.DEFAULT);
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
    /// Test field infos read/write with random fields, with different values.
    /// </summary>
    public virtual void TestRandom()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Codec codec = GetCodec();
        Org.Apache.Lucene.Index.SegmentInfo segmentInfo = NewSegmentInfo(dir, "_123");
        // generate a bunch of fields
        int numFields = AtLeast(2000);
        HashSet<string> fieldNames = new HashSet();
        for (int i = 0; i < numFields; i++)
        {
            fieldNames.Add(TestUtil.RandomUnicodeString(Random()));
        }

        string softDeletesField = Random().NextBoolean() ? TestUtil.RandomUnicodeString(Random()) : null;
        string parentField = Random().NextBoolean() ? TestUtil.RandomUnicodeString(Random()) : null;
        if (softDeletesField != null && softDeletesField.Equals(parentField))
        {
            parentField = null;
        }

        var builder = INDEX_PACKAGE_ACCESS.NewFieldInfosBuilder(softDeletesField, parentField);
        foreach (string field in fieldNames)
        {
            IndexableFieldType fieldType = RandomFieldType(Random(), field);
            bool storeTermVectors = false;
            bool storePayloads = false;
            bool omitNorms = false;
            if (fieldType.IndexOptions() != IndexOptions.NONE)
            {
                storeTermVectors = fieldType.StoreTermVectors();
                omitNorms = fieldType.OmitNorms();
                if (fieldType.IndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0)
                {
                    storePayloads = Random().NextBoolean();
                }
            }

            DocValuesSkipIndexType docValuesSkipIndexType = DocValuesSkipIndexType.NONE;
            if (EnumSet.Of(DocValuesType.NUMERIC, DocValuesType.SORTED, DocValuesType.SORTED_NUMERIC, DocValuesType.SORTED_SET).Contains(fieldType.DocValuesType()))
            {
                docValuesSkipIndexType = fieldType.DocValuesSkipIndexType();
            }

            FieldInfo fi = new FieldInfo(field, -1, storeTermVectors, omitNorms, storePayloads, fieldType.IndexOptions(), fieldType.DocValuesType(), docValuesSkipIndexType, -1, new Dictionary(), fieldType.PointDimensionCount(), fieldType.PointIndexDimensionCount(), fieldType.PointNumBytes(), fieldType.VectorDimension(), fieldType.VectorEncoding(), fieldType.VectorSimilarityFunction(), field.Equals(softDeletesField), field.Equals(parentField));
            AddAttributes(fi);
            builder.Add(fi);
        }

        FieldInfos infos = builder.Finish();
        codec.FieldInfosFormat().Write(dir, segmentInfo, "", infos, IOContext.DEFAULT);
        FieldInfos infos2 = codec.FieldInfosFormat().Read(dir, segmentInfo, "", IOContext.DEFAULT);
        AssertEquals(infos, infos2);
        dir.Dispose();
    }

    private int GetVectorsMaxDimensions(string fieldName)
    {
        return Codec.GetDefault().KnnVectorsFormat().GetMaxDimensions(fieldName);
    }

    private IndexableFieldType RandomFieldType(Random r, string fieldName)
    {
        FieldType type = new FieldType();
        if (r.NextBoolean())
        {
            IndexOptions[] values = IndexOptions.Values();
            type.SetIndexOptions(values[r.NextInt(values.Length)]);
            type.SetOmitNorms(r.NextBoolean());
            if (r.NextBoolean())
            {
                type.SetStoreTermVectors(true);
                if (type.IndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) >= 0)
                {
                    type.SetStoreTermVectorPositions(r.NextBoolean());
                    type.SetStoreTermVectorOffsets(r.NextBoolean());
                    if (type.StoreTermVectorPositions())
                    {
                        type.SetStoreTermVectorPayloads(r.NextBoolean());
                    }
                }
            }
        }

        if (r.NextBoolean())
        {
            DocValuesType[] values = DocValuesType.Values();
            DocValuesType current = values[r.NextInt(values.Length)];
            type.SetDocValuesType(values[r.NextInt(values.Length)]);
            if (current == DocValuesType.NUMERIC || current == DocValuesType.SORTED_NUMERIC || current == DocValuesType.SORTED || current == DocValuesType.SORTED_SET)
            {
                type.SetDocValuesSkipIndexType(SupportDocValuesSkipIndex() ? DocValuesSkipIndexType.RANGE : DocValuesSkipIndexType.NONE);
            }
        }

        if (r.NextBoolean())
        {
            int dimension = 1 + r.NextInt(PointValues.MAX_DIMENSIONS);
            int indexDimension = 1 + r.NextInt(Math.Min(dimension, PointValues.MAX_INDEX_DIMENSIONS));
            int dimensionNumBytes = 1 + r.NextInt(PointValues.MAX_NUM_BYTES);
            type.SetDimensions(dimension, indexDimension, dimensionNumBytes);
        }

        if (r.NextBoolean() && GetVectorsMaxDimensions(fieldName) > 0)
        {
            int dimension = 1 + r.NextInt(GetVectorsMaxDimensions(fieldName));
            VectorSimilarityFunction similarityFunction = RandomPicks.RandomFrom(r, VectorSimilarityFunction.Values());
            VectorEncoding encoding = RandomPicks.RandomFrom(r, VectorEncoding.Values());
            type.SetVectorAttributes(dimension, encoding, similarityFunction);
        }

        return type;
    }

    /// <summary>
    /// Hook to add any codec attributes to fieldinfo instances added in this test.
    /// </summary>
    protected virtual void AddAttributes(FieldInfo fi)
    {
    }

    /// <summary>
    /// equality for entirety of fieldinfos
    /// </summary>
    protected virtual void AssertEquals(FieldInfos expected, FieldInfos actual)
    {
        AssertEquals(expected.Count, actual.Count);
        foreach (FieldInfo expectedField in expected)
        {
            FieldInfo actualField = actual.FieldInfo(expectedField.number);
            AssertNotNull(actualField);
            AssertEquals(expectedField, actualField);
        }
    }

    /// <summary>
    /// equality for two individual fieldinfo objects
    /// </summary>
    protected virtual void AssertEquals(FieldInfo expected, FieldInfo actual)
    {
        AssertEquals(expected.number, actual.number);
        AssertEquals(expected.name, actual.name);
        AssertEquals(expected.GetDocValuesType(), actual.GetDocValuesType());
        AssertEquals(expected.DocValuesSkipIndexType(), actual.DocValuesSkipIndexType());
        AssertEquals(expected.GetIndexOptions(), actual.GetIndexOptions());
        AssertEquals(expected.HasNorms(), actual.HasNorms());
        AssertEquals(expected.HasPayloads(), actual.HasPayloads());
        AssertEquals(expected.HasTermVectors(), actual.HasTermVectors());
        AssertEquals(expected.OmitsNorms(), actual.OmitsNorms());
        AssertEquals(expected.GetDocValuesGen(), actual.GetDocValuesGen());
    }

    /// <summary>
    /// Returns a new fake segment
    /// </summary>
    protected static Org.Apache.Lucene.Index.SegmentInfo NewSegmentInfo(Org.Apache.Lucene.Store.Directory dir, string name)
    {
        Org.Apache.Lucene.Util.Version minVersion = Random().NextBoolean() ? null : Version.LATEST;
        return new Org.Apache.Lucene.Index.SegmentInfo(dir, Version.LATEST, minVersion, name, 10000, false, false, Codec.GetDefault(), Collections.EmptyMap(), StringHelper.RandomId(), Collections.EmptyMap(), null);
    }

    protected override void AddRandomFields(Org.Apache.Lucene.Document.Document doc)
    {
        doc.Add(new StoredField("foobar", TestUtil.RandomSimpleString(Random())));
    }

    private FieldInfo CreateFieldInfo()
    {
        return new FieldInfo("field", -1, false, false, false, TextField.TYPE_STORED.IndexOptions(), DocValuesType.NONE, DocValuesSkipIndexType.NONE, -1, new Dictionary(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, false, false);
    }
}