using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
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
using static System.Text.Encoding;

namespace Lucene.Index;
public class TestCheckIndex : BaseTestCheckIndex
{
    private Lucene.Store.Directory directory;
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
    }

    public override void Dispose()
    {
        directory.Dispose();
        base.Dispose();
    }

    public virtual void TestDeletedDocs()
    {
        TestDeletedDocs(directory);
    }

    public virtual void TestChecksumsOnly()
    {
        TestChecksumsOnly(directory);
    }

    public virtual void TestChecksumsOnlyVerbose()
    {
        TestChecksumsOnlyVerbose(directory);
    }

    public virtual void TestObtainsLock()
    {
        TestObtainsLock(directory);
    }

    public virtual void TestCheckIndexAllValid()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int liveDocCount = 1 + Random().NextInt(10);
            Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
            config.SetIndexSort(new Sort(new SortField("sort_field", SortField.Type.INT, true)));
            config.SetSoftDeletesField("soft_delete");
            // preserves soft-deletes across merges
            config.SetMergePolicy(new SoftDeletesRetentionMergePolicy("soft_delete", () => MatchAllDocsQuery.INSTANCE, config.GetMergePolicy()));
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config))
            {
                for (int i = 0; i < liveDocCount; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    // stored field
                    doc.Add(new StringField("id", System.Convert.ToString(Random().NextInt()), Field.Store.YES));
                    doc.Add(new StoredField("field", "value" + TestUtil.RandomSimpleString(Random())));
                    // vector
                    doc.Add(new KnnFloatVectorField("v1", RandomVector(3)));
                    doc.Add(new KnnFloatVectorField("v2", RandomVector(3)));
                    // doc value
                    doc.Add(new NumericDocValuesField("dv", Random().NextLong()));
                    // doc value with skip index
                    doc.Add(NumericDocValuesField.IndexedField("dv_skip", Random().NextLong()));
                    // point value
                    byte[] point = new byte[4];
                    NumericUtils.IntToSortableBytes(Random().NextInt(), point, 0);
                    doc.Add(new BinaryPoint("point", point));
                    // term vector
                    Token token1 = new AnonymousToken("bar", 0, 3);
                    Token token2 = new AnonymousToken1("bar", 4, 8);
                    FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
                    ft.SetStoreTermVectors(true);
                    ft.SetStoreTermVectorPositions(true);
                    ft.SetStoreTermVectorPayloads(true);
                    doc.Add(new Lucene.Document.Field("termvector", new CannedTokenStream(token1, token2), ft));
                    w.AddDocument(doc);
                }

                Lucene.Document.Document tombstone = new Lucene.Document.Document();
                tombstone.Add(new NumericDocValuesField("soft_delete", 1));
                w.SoftUpdateDocument(new Term("id", "1"), tombstone, new NumericDocValuesField("soft_delete", 1));
                w.ForceMerge(1);
            }

            System.IO.MemoryStream output = new System.IO.MemoryStream();
            CheckIndex.Status status = TestUtil.CheckIndex(dir, CheckIndex.Level.MIN_LEVEL_FOR_INTEGRITY_CHECKS, true, true, output);
            AssertEquals(1, status.segmentInfos.Count);
            CheckIndex.Status.SegmentInfoStatus segStatus = status.segmentInfos[0];
            // confirm live docs testing status
            AssertEquals(0, segStatus.liveDocStatus.numDeleted);
            AssertTrue(output.ToString(UTF8).Contains("test: check live docs"));
            AssertNull(segStatus.liveDocStatus.error);
            // confirm field infos testing status
            AssertEquals(9, segStatus.fieldInfoStatus.totFields);
            AssertTrue(output.ToString(UTF8).Contains("test: field infos"));
            AssertNull(segStatus.fieldInfoStatus.error);
            // confirm field norm (from term vector) testing status
            AssertEquals(1, segStatus.fieldNormStatus.totFields);
            AssertTrue(output.ToString(UTF8).Contains("test: field norms"));
            AssertNull(segStatus.fieldNormStatus.error);
            // confirm term index testing status
            AssertTrue(segStatus.termIndexStatus.termCount > 0);
            AssertTrue(segStatus.termIndexStatus.totFreq > 0);
            AssertTrue(segStatus.termIndexStatus.totPos > 0);
            AssertTrue(output.ToString(UTF8).Contains("test: terms, freq, prox"));
            AssertNull(segStatus.termIndexStatus.error);
            // confirm stored field testing status
            // add storedField from tombstone doc
            AssertEquals(liveDocCount + 1, segStatus.storedFieldStatus.docCount);
            AssertEquals(2 * liveDocCount, segStatus.storedFieldStatus.totFields);
            AssertTrue(output.ToString(UTF8).Contains("test: stored fields"));
            AssertNull(segStatus.storedFieldStatus.error);
            // confirm term vector testing status
            AssertEquals(liveDocCount, segStatus.termVectorStatus.docCount);
            AssertEquals(liveDocCount, segStatus.termVectorStatus.totVectors);
            AssertTrue(output.ToString(UTF8).Contains("test: term vectors"));
            AssertNull(segStatus.termVectorStatus.error);
            // confirm doc values testing status
            AssertEquals(3, segStatus.docValuesStatus.totalNumericFields);
            AssertEquals(1, segStatus.docValuesStatus.totalSkippingIndex);
            AssertTrue(output.ToString(UTF8).Contains("test: docvalues"));
            AssertNull(segStatus.docValuesStatus.error);
            // confirm point values testing status
            AssertEquals(1, segStatus.pointsStatus.totalValueFields);
            AssertEquals(liveDocCount, segStatus.pointsStatus.totalValuePoints);
            AssertTrue(output.ToString(UTF8).Contains("test: points"));
            AssertNull(segStatus.pointsStatus.error);
            // confirm vector testing status
            AssertEquals(2 * liveDocCount, segStatus.vectorValuesStatus.totalVectorValues);
            AssertEquals(2, segStatus.vectorValuesStatus.totalKnnVectorFields);
            AssertTrue(output.ToString(UTF8).Contains("test: vectors"));
            AssertNull(segStatus.vectorValuesStatus.error);
            // confirm index sort testing status
            AssertTrue(output.ToString(UTF8).Contains("test: index sort"));
            AssertNull(segStatus.indexSortStatus.error);
            // confirm soft deletes testing status
            AssertTrue(output.ToString(UTF8).Contains("test: check soft deletes"));
            AssertNull(segStatus.softDeletesStatus.error);
        }
    }

    private sealed class AnonymousToken : Token
    {
        public AnonymousToken(string text, int start, int end) : base(text, start, end)
        {
            SetPayload(new BytesRef("pay1"));
        }
    }

    private sealed class AnonymousToken1 : Token
    {
        public AnonymousToken1(string text, int start, int end) : base(text, start, end)
        {
            SetPayload(new BytesRef("pay2"));
        }
    }

    public virtual void TestInvalidThreadCountArgument()
    {
        string[] args = new string[]
        {
            "-threadCount",
            "0"
        };
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => CheckIndex.ParseOptions(args)));
    }

    private float[] RandomVector(int dim)
    {
        float[] v = new float[dim];
        for (int i = 0; i < dim; i++)
        {
            v[i] = Random().NextFloat();
        }

        VectorUtil.L2normalize(v);
        return v;
    }

    // Never deletes any commit points!  Do not use in production!!
    private class DeleteNothingIndexDeletionPolicy : IndexDeletionPolicy
    {
        public static readonly IndexDeletionPolicy INSTANCE = new DeleteNothingIndexDeletionPolicy();
        private DeleteNothingIndexDeletionPolicy()
        {
        }

        public override void OnInit(IReadOnlyList<IndexCommit> commits)
        {
        }

        public override void OnCommit(IReadOnlyList<IndexCommit> commits)
        {
        }
    }

    // https://github.com/apache/lucene/issues/7820 -- when the most recent commit point in
    // the index is OK, but older commit points are broken, CheckIndex fails to detect and
    // correct that, while opening an IndexWriter on the index will fail since IndexWriter
    // loads all commit points on init
    public virtual void TestPriorBrokenCommitPoint()
    {
        using (MockDirectoryWrapper dir = NewMockDirectory())
        {
            // disable this normally useful test infra feature since this test intentionally leaves broken
            // indices:
            dir.SetCheckIndexOnClose(false);
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE).SetIndexDeletionPolicy(DeleteNothingIndexDeletionPolicy.INSTANCE);
            using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
            {
                // create first segment, and commit point referencing only segment 0
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new StringField("id", "a", Field.Store.NO));
                iw.AddDocument(doc);
                iw.Commit();
                // NOTE: we are (illegally) relying on precise file naming here -- if Codec or IW's
                // behaviour changes, this may need fixing:
                AssertTrue(SlowFileExists(dir, "_0.si"));
                // create second segment, and another commit point referencing only segment 1
                doc.Add(new StringField("id", "a", Field.Store.NO));
                iw.UpdateDocument(new Term("id", "a"), doc);
                iw.Commit();
                // NOTE: we are (illegally) relying on precise file naming here -- if Codec or IW's
                // behaviour changes, this may need fixing:
                AssertTrue(SlowFileExists(dir, "_0.si"));
                AssertTrue(SlowFileExists(dir, "_1.si"));
            }

            using (CheckIndex checkers = new CheckIndex(dir))
            {
                CheckIndex.Status checkIndexStatus = checkers.DoCheckIndex();
                AssertTrue(checkIndexStatus.clean);
            }

            // now corrupt segment 0, which is referenced by only the first commit point, by removing its
            // .si file (_0.si)
            dir.DeleteFile("_0.si");
            using (CheckIndex checkers = new CheckIndex(dir))
            {
                CheckIndex.Status checkIndexStatus = checkers.DoCheckIndex();
                AssertFalse(checkIndexStatus.clean);
            }
        }
    }

    public virtual void TestCorruptSegmentInfoNamesTheSegment()
    {
        foreach (string corruption in ListUtils.Of("delete-si", "truncate-si"))
        {
            using (MockDirectoryWrapper dir = NewMockDirectory())
            {
                // this test intentionally leaves a broken index behind
                dir.SetCheckIndexOnClose(false);

                Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
                using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
                {
                    for (int seg = 0; seg < 2; seg++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(new StringField("id", "d" + seg, Field.Store.NO));
                        iw.AddDocument(doc);
                        iw.Commit();
                    }
                }

                // NOTE: relying on precise file naming, as testPriorBrokenCommitPoint above already does.
                if (corruption.Equals("delete-si"))
                {
                    dir.DeleteFile("_1.si");
                }
                else
                {
                    Truncate(dir, "_1.si");
                }

                // Reading the commit point names the segment whose .si could not be read, and keeps the
                // root cause.
                CorruptSegmentInfoException e = ExpectThrows<CorruptSegmentInfoException>(typeof(CorruptSegmentInfoException), () => SegmentInfos.ReadCommit(dir, SegmentInfos.GetLastCommitSegmentsFileName(dir), 0));
                AssertEquals(corruption, "_1", e.GetSegmentName());
                // the root cause must be the codec's own failure.
                Exception cause = e.GetCause();
                AssertNotNull(corruption, cause);
                if (corruption.Equals("delete-si"))
                {
                    AssertTrue(corruption + ": " + cause, cause is FileNotFoundException);
                }
                else
                {
                    AssertTrue(corruption + ": " + cause, cause is System.IO.IOException);
                }

                // the file is named by this exception's message rather than the cause's: a truncated file
                // may surface as a bare EOFException (e.g. SimpleText codec on a ByteBuffersDirectory)

                AssertTrue(corruption + ": " + e.GetMessage(), e.GetMessage().Contains("_1.si"));

                // ... and CheckIndex reports it rather than only that something was unreadable
                MemoryStream @out = new MemoryStream();
                using (CheckIndex checker = new CheckIndex(dir))
                {
                    checker.SetInfoStream(new System.IO.StreamWriter(@out, Encoding.UTF8).WithFlush(), false);
                    CheckIndex.Status status = checker.DoCheckIndex();

                    AssertFalse(corruption, status.clean);
                    AssertTrue(corruption, status.missingSegments);
                    AssertEquals(corruption, "_1", status.brokenSegmentName);
                }

                AssertTrue(Encoding.UTF8.GetString(@out.ToArray()), Encoding.UTF8.GetString(@out.ToArray()).Contains("could not read segment \"_1\""));
            }
        }
    }

    public virtual void TestSegmentInfoIOExceptionDoesNotThrowCorruptionException()
    {
        foreach (string failure in ListUtils.Of("fail-open", "fail-read"))
        {
            using (Lucene.Store.Directory dir = NewDirectory())
            {
                Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
                using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
                {
                    for (int seg = 0; seg < 2; seg++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(new StringField("id", "d" + seg, Field.Store.NO));
                        iw.AddDocument(doc);
                        iw.Commit();
                    }
                }

                Lucene.Store.Directory failingDir = new AnonymousFilterDirectory(failure, dir);

                System.IO.IOException e = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), () => SegmentInfos.ReadCommit(failingDir, SegmentInfos.GetLastCommitSegmentsFileName(failingDir), 0));
                AssertFalse(failure + ": " + e, e is CorruptIndexException);
                AssertTrue(failure + ": " + e, e.GetMessage().StartsWith("simulated I/O failure"));

                // ... and CheckIndex does not blame the segment for it
                using (CheckIndex checker = new CheckIndex(failingDir))
                {
                    CheckIndex.Status status = checker.DoCheckIndex();

                    AssertFalse(failure, status.clean);
                    AssertTrue(failure, status.missingSegments);
                    AssertNull(failure, status.brokenSegmentName);
                }
            }
        }
    }

    private sealed class AnonymousFilterDirectory(string failure, Lucene.Store.Directory dir) : FilterDirectory(dir)
    {
        public override IndexInput OpenInput(string name, IOContext context)
        {
            if (name.Equals("_1.si") == false)
            {
                return base.OpenInput(name, context);
            }

            if (failure.Equals("fail-open"))
            {
                throw new System.IO.IOException("simulated I/O failure opening " + name);
            }

            IndexInput @in = base.OpenInput(name, context);
            return new AnonymousFilterIndexInput(name, @in);
        }

        private sealed class AnonymousFilterIndexInput(string name, IndexInput @in) : FilterIndexInput("failing(" + @in + ")", @in)
        {
            public override byte ReadByte()
            {
                throw new System.IO.IOException("simulated I/O failure reading " + name);
            }

            public override void ReadBytes(byte[] b, int offset, int len)
            {
                throw new System.IO.IOException("simulated I/O failure reading " + name);
            }
        }
    }

    /// <summary>
    /// Rewrites {@code name} keeping only its first 70% of bytes.
    /// </summary>
    private static void Truncate(Lucene.Store.Directory dir, string name)
    {
        byte[] bytes;
        using (IndexInput @in = dir.OpenInput(name, IOContext.READONCE))
        {
            bytes = new byte[(int)(@in.Length() * 0.7)];
            @in.ReadBytes(bytes, 0, bytes.Length);
        }

        dir.DeleteFile(name);
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput(name, IOContext.DEFAULT))
        {
            @out.WriteBytes(bytes, bytes.Length);
        }
    }
}