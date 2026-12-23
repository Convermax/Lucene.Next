using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Document;
using Lucene.Search;
using static J2N.DummyAssert;
using static Lucene.Search.DocIdSetIterator;
using Lucene.Store;
using static Lucene.Tests.Util.LuceneTestCase;
using static Lucene.Tests.Util.LuceneTestCaseParent;
using static Lucene.Tests.Util.RandomLongValues;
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
using System.Globalization;

namespace Lucene.Tests.Index;
/// <summary>
/// Writes random doc values with the codec under test, and checks the bulk methods of the doc values
/// that are read back against an in-memory model of the values: {@code intoBitSet}, {@code
/// intoArray} and {@code docIDRunEnd} of every kind, and the methods that are specific to a kind,
/// such as {@code longValues} and {@code rangeIntoBitSet}. The iteration of the doc values and the
/// skip index are checked by other tests.
///
/// <p>The values of each kind of doc values are generated in up to three consecutive regions of
/// documents, so that the encoding of each part of a segment may differ. The index is written in
/// several segments, optionally with updates and deletes, checked, merged and checked again. The
/// subclasses add the checks that are specific to the kind of doc values.
/// </summary>
internal abstract class DocValuesBulkFuzz
{
    /// <summary>
    /// The kinds of doc values that are fuzzed.
    /// </summary>
    internal enum Kind
    {
        NUMERIC, SORTED_NUMERIC, BINARY, SORTED, SORTED_SET
    }

    /// <summary>
    /// Wraps the readers that are used for checks, for example to read merge instances.
    /// </summary>
    internal delegate DirectoryReader ReaderWrapper(DirectoryReader reader);

    /// <summary>
    /// A range of docs, and the offset that is subtracted from the docs to get bits of a bit set.
    /// </summary>
    internal record DocRange(int fromDoc, int toDoc, int offset)
    {
        internal virtual FixedBitSet NewBitSet()
        {
            return new FixedBitSet(toDoc - offset);
        }
    }

    /// <summary>
    /// Some docs in ascending order, and where to read them and write their values in arrays.
    /// </summary>
    internal record Batch(int size, int[] docs, int docsOffset, int valuesOffset)
    {
    }

    internal static readonly string FIELD = "dv";
    internal static readonly string ID_FIELD = "id";

    /// <summary>
    /// Fuzzes every shape of data for a kind of doc values, on small indexes unless this is a nightly
    /// run, in which case the indexes are bigger and every shape is repeated.
    /// </summary>
    internal static void RunAll(Kind kind, ReaderWrapper readerWrapper)
    {
        int iterations = TEST_NIGHTLY ? 5 : 1;
        for (int i = 0; i < iterations; i++)
        {
            switch (kind)
            {
                case Kind.NUMERIC:
                case Kind.SORTED_NUMERIC:
                    {
                        foreach (Distribution distribution in Enum.GetValues<Distribution>())
                        {
                            new NumericDocValuesBulkFuzz(kind, distribution, readerWrapper).Run();
                        }
                    }

                    break;
                case Kind.BINARY:
                case Kind.SORTED:
                case Kind.SORTED_SET:
                    {
                        foreach (BytesDocValuesBulkFuzz.Shape shape in Enum.GetValues<BytesDocValuesBulkFuzz.Shape>())
                        {
                            new BytesDocValuesBulkFuzz(kind, shape, readerWrapper).Run();
                        }
                    }

                    break;
            }
        }
    }

    internal readonly Kind kind;
    internal readonly int numDocs;
    internal readonly bool skipIndex;
    private readonly ReaderWrapper readerWrapper;

    internal DocValuesBulkFuzz(Kind kind, ReaderWrapper readerWrapper)
    {
        Random random = LuceneTestCase.Random();
        this.kind = kind;
        this.readerWrapper = readerWrapper;
        this.numDocs = TEST_NIGHTLY ? TestUtil.NextInt(random, 20_000, 70_000) : TestUtil.NextInt(random, 100, 5_000);
        this.skipIndex = random.NextBoolean();
    }

    /// <summary>
    /// Whether the doc with this id has a value in the model.
    /// </summary>
    internal abstract bool HasValue(int id);

    /// <summary>
    /// Adds the doc values of the doc with this id to a document.
    /// </summary>
    internal abstract void AddFields(Lucene.Document.Document doc, int id);

    /// <summary>
    /// Updates some values of the index, and the model.
    /// </summary>
    internal virtual void ApplyUpdates(RandomIndexWriter writer)
    {
    }

    internal abstract SegmentCheck NewSegmentCheck(LeafReader reader);

    // the docs that are expected to match when there is no condition on the values
    internal static bool EveryDoc(int doc)
    {
        return true;
    }

    internal static Term IdTerm(int id)
    {
        return new Term(ID_FIELD, Convert.ToString(id));
    }

    internal void Run()
    {
        Random random = LuceneTestCase.Random();
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            RandomIndexWriter writer = new RandomIndexWriter(random, dir, NewIndexWriterConfig());
            for (int id = 0; id < numDocs; id++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new StringField(ID_FIELD, Convert.ToString(id), Field.Store.YES));
                AddFields(doc, id);
                writer.AddDocument(doc);
                if (random.NextInt(numDocs / 3 + 1) == 0)
                {
                    writer.Commit();
                }
            }

            ApplyUpdates(writer);
            if (random.NextBoolean())
            {
                int numDeletes = random.NextInt(numDocs / 5 + 1);
                for (int i = 0; i < numDeletes; i++)
                {
                    writer.DeleteDocuments(IdTerm(random.NextInt(numDocs)));
                }
            }

            writer.Commit();
            Verify(dir);

            switch (random.NextInt(3))
            {
                case 0:
                    writer.ForceMerge(1);
                    break;
                case 1:
                    writer.ForceMerge(random.NextInt(2, 4));
                    break;
                default:
                    {
                        // keep the segments that are there
                    }

                    break;
            }

            writer.Dispose();
            Verify(dir);
        }
    }

    private void Verify(Lucene.Store.Directory dir)
    {
        using (DirectoryReader reader = readerWrapper(DirectoryReader.Open(dir)))
        {
            TestUtil.CheckReader(reader);
            foreach (LeafReaderContext context in reader.Leaves())
            {
                NewSegmentCheck(context.Reader()).Run();
            }
        }
    }

    /// <summary>
    /// The checks of the doc values of one segment.
    /// </summary>
    internal abstract class SegmentCheck
    {
        internal readonly DocValuesBulkFuzz outer;
        internal readonly LeafReader reader;
        internal readonly int maxDoc;
        internal readonly int[] ids;
        internal readonly Bits liveDocs;
        // the docs of the segment that have a value, which may include deleted docs
        internal readonly int[] docsWithValues;

        internal SegmentCheck(DocValuesBulkFuzz outer, LeafReader reader)
        {
            this.outer = outer;
            this.reader = reader;
            this.maxDoc = reader.MaxDoc();
            this.liveDocs = reader.GetLiveDocs();
            this.ids = new int[maxDoc];
            StoredFields storedFields = reader.StoredFields();
            for (int doc = 0; doc < maxDoc; doc++)
            {
                ids[doc] = int.Parse(storedFields.Document(doc, Collections.Singleton(ID_FIELD)).Get(ID_FIELD));
            }

            this.docsWithValues = Enumerable.Range(0, maxDoc).Where(doc => outer.HasValue(ids[doc])).ToArray();
        }

        /// <summary>
        /// Returns a new iterator over the docs that have a value, or null if there are none.
        /// </summary>
        internal abstract DocIdSetIterator NewIterator();

        /// <summary>
        /// Adds the checks that are specific to the kind of doc values.
        /// </summary>
        internal virtual void CheckExtras()
        {
        }

        internal void Run()
        {
            CheckIntoBitSet();
            CheckIntoArray();
            CheckDocIDRunEnd();
            CheckExtras();
        }

        internal bool IsLive(int doc)
        {
            return liveDocs == null || liveDocs.Get(doc);
        }

        internal int FirstDocWithValueFrom(int target)
        {
            int index = Array.BinarySearch(docsWithValues, target);
            index = index >= 0 ? index : -index - 1;
            return index < docsWithValues.Length ? docsWithValues[index] : NO_MORE_DOCS;
        }

        internal int RandomJump()
        {
            Random random = LuceneTestCase.Random();
            return (random.NextInt(4)) switch
            {
                0 => 0,
                1 => random.NextInt(4),
                2 => random.NextInt(100),
                _ => random.NextInt(maxDoc + 1)
            };
        }

        /// <summary>
        /// Returns a range of docs that starts at or after a doc.
        /// </summary>
        internal DocRange RandomDocRange(int minFromDoc)
        {
            Random random = LuceneTestCase.Random();
            int fromDoc = random.NextInt(minFromDoc, maxDoc);
            int toDoc = Math.Min(maxDoc, fromDoc + 1 + RandomJump());
            return new DocRange(fromDoc, toDoc, fromDoc - random.NextInt(130));
        }

        // some of the bits before the range are set, to check that they are not cleared
        internal FixedBitSet NewPresetBitSet(DocRange range)
        {
            FixedBitSet bitSet = range.NewBitSet();
            for (int bit = 0; bit < range.fromDoc - range.offset; bit++)
            {
                if (LuceneTestCase.Random().NextInt(4) == 0)
                {
                    bitSet.Set(bit);
                }
            }

            return bitSet;
        }

        // compares the live docs of a range with the docs that are expected to match, as the values of
        // deleted docs may not be up to date
        internal void AssertMatches(string message, DocRange range, FixedBitSet preset, FixedBitSet actual, Func<int, bool> expectedMatch)
        {
            for (int bit = 0; bit < range.fromDoc - range.offset; bit++)
            {
                AssertEquals(message + " bit " + bit, preset.Get(bit), actual.Get(bit));
            }

            for (int doc = range.fromDoc; doc < range.toDoc; doc++)
            {
                if (IsLive(doc))
                {
                    bool expected = outer.HasValue(ids[doc]) && expectedMatch(doc);
                    AssertEquals(message + " doc " + doc, expected, actual.Get(doc - range.offset));
                }
            }
        }

        /// <summary>
        /// Returns some docs in ascending order.
        /// </summary>
        internal Batch RandomBatch()
        {
            Random random = LuceneTestCase.Random();
            TreeSet<int> chosen = new TreeSet<int>();
            for (int i = random.NextInt(1, Math.Min(maxDoc, 64) + 1); i > 0; i--)
            {
                chosen.Add(random.NextInt(maxDoc));
            }

            int docsOffset = random.NextInt(3);
            int[] docs = new int[docsOffset + chosen.Count];
            int index = docsOffset;
            foreach (int doc in chosen)
            {
                docs[index++] = doc;
            }

            return new Batch(chosen.Count, docs, docsOffset, random.NextInt(3));
        }

        // returns an iterator that is positioned on a doc with a value, or null if there is none
        private DocIdSetIterator PositionedIterator()
        {
            DocIdSetIterator iterator = NewIterator();
            if (iterator == null)
            {
                return null;
            }

            return iterator.Advance(LuceneTestCase.Random().NextInt(maxDoc)) == NO_MORE_DOCS ? null : iterator;
        }

        private void CheckIntoBitSet()
        {
            for (int round = 0; round < 5; round++)
            {
                DocIdSetIterator iterator = PositionedIterator();
                if (iterator == null)
                {
                    return;
                }

                int doc = iterator.DocID();
                int upTo = Math.Min(maxDoc, doc + 1 + RandomJump());
                DocRange range = new DocRange(doc, upTo, doc - LuceneTestCase.Random().NextInt(130));
                FixedBitSet preset = NewPresetBitSet(range);
                FixedBitSet actual = preset.Clone();
                iterator.IntoBitSet(upTo, actual, range.offset);
                AssertMatches("intoBitSet", range, preset, actual, EveryDoc);
                AssertEquals("position after intoBitSet", FirstDocWithValueFrom(upTo), iterator.DocID());
            }
        }

        private void CheckIntoArray()
        {
            for (int round = 0; round < 5; round++)
            {
                DocIdSetIterator iterator = PositionedIterator();
                if (iterator == null)
                {
                    return;
                }

                int upTo = Math.Min(maxDoc, iterator.DocID() + 1 + RandomJump());
                int index = Array.BinarySearch(docsWithValues, iterator.DocID());
                AssertTrue("doc " + iterator.DocID() + " has a value", index >= 0);
                while (true)
                {
                    int[] docs = new int[LuceneTestCase.Random().NextInt(1, 40)];
                    int below = 0;
                    while (index + below < docsWithValues.Length && docsWithValues[index + below] < upTo)
                    {
                        below++;
                    }

                    int size = iterator.IntoArray(upTo, docs);
                    AssertEquals("number of docs copied by intoArray", Math.Min(docs.Length, below), size);
                    for (int i = 0; i < size; i++)
                    {
                        AssertEquals(docsWithValues[index + i], docs[i]);
                    }

                    index += size;
                    int expectedPosition = index < docsWithValues.Length ? docsWithValues[index] : NO_MORE_DOCS;
                    AssertEquals("position after intoArray", expectedPosition, iterator.DocID());
                    if (size == 0)
                    {
                        break;
                    }
                }
            }
        }

        private void CheckDocIDRunEnd()
        {
            for (int round = 0; round < 5; round++)
            {
                DocIdSetIterator iterator = PositionedIterator();
                if (iterator == null)
                {
                    return;
                }

                for (int i = 0; i < 5 && iterator.DocID() != NO_MORE_DOCS; i++)
                {
                    int doc = iterator.DocID();
                    int runEnd = iterator.DocIDRunEnd();
                    AssertTrue("run end " + runEnd + " is after " + doc, runEnd > doc);
                    AssertEquals("position after docIDRunEnd", doc, iterator.DocID());
                    for (int inRun = doc; inRun < Math.Min(runEnd, maxDoc); inRun++)
                    {
                        AssertTrue("doc " + inRun + " is in the run of " + doc, outer.HasValue(ids[inRun]));
                    }

                    iterator.Advance(Math.Max(doc + 1, runEnd) + RandomJump());
                }
            }
        }
    }
}
