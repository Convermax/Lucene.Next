using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Tests.Search;
public abstract class BaseRangeFieldQueryTestCase : LuceneTestCase
{
    protected abstract Org.Apache.Lucene.Document.Field NewRangeField(Range box);
    protected abstract Query NewIntersectsQuery(Range box);
    protected abstract Query NewContainsQuery(Range box);
    protected abstract Query NewWithinQuery(Range box);
    protected abstract Query NewCrossesQuery(Range box);
    protected abstract Range NextRange(int dimensions);
    protected virtual int Dimension()
    {
        return Random().NextInt(4) + 1;
    }

    public virtual void TestRandomTiny()
    {
        // Make sure single-leaf-node case is OK:
        for (int i = 0; i < 10; ++i)
        {
            DoTestRandom(10, false);
        }
    }

    public virtual void TestRandomMedium()
    {
        DoTestRandom(1000, false);
    }

    public virtual void TestRandomBig()
    {
        DoTestRandom(200000, false);
    }

    public virtual void TestMultiValued()
    {
        DoTestRandom(1000, true);
    }

    public virtual void TestAllEqual()
    {
        int numDocs = AtLeast(1000);
        int dimensions = Dimension();
        Range[][] ranges = new Range[numDocs][];
        Range[] theRange = new Range[]
        {
            NextRange(dimensions)
        };
        DummyArrays.Fill(ranges, theRange);
        Verify(ranges);
    }

    // Force low cardinality leaves
    public virtual void TestLowCardinality()
    {
        int numDocs = AtLeast(1000);
        int dimensions = Dimension();
        int cardinality = TestUtil.NextInt(Random(), 2, 20);
        Range[][] diffRanges = new Range[cardinality][];
        for (int i = 0; i < cardinality; i++)
        {
            diffRanges[i] = new Range[]
            {
                NextRange(dimensions)
            };
        }

        Range[][] ranges = new Range[numDocs][];
        for (int i = 0; i < numDocs; i++)
        {
            ranges[i] = diffRanges[Random().NextInt(cardinality)];
        }

        Verify(ranges);
    }

    private void DoTestRandom(int count, bool multiValued)
    {
        int numDocs = AtLeast(count);
        int dimensions = Dimension();
        if (VERBOSE)
        {
            System.@out.Println("TEST: numDocs=" + numDocs);
        }

        Range[][] ranges = new Range[numDocs][];
        bool haveRealDoc = true;
        nextdoc:
            for (int id = 0; id < numDocs; ++id)
            {
                int x = Random().NextInt(20);
                if (ranges[id] == null)
                {
                    ranges[id] = new Range[]
                    {
                        NextRange(dimensions)
                    };
                }

                if (x == 17)
                {
                    // some docs don't have a box:
                    ranges[id][0].isMissing = true;
                    if (VERBOSE)
                    {
                        System.@out.Println("  id=" + id + " is missing");
                    }

                    continue;
                }

                if (multiValued == true && Random().NextBoolean())
                {
                    // randomly add multi valued documents (up to 2 fields)
                    int n = Random().NextInt(2) + 1;
                    ranges[id] = new Range[n];
                    for (int i = 0; i < n; ++i)
                    {
                        ranges[id][i] = NextRange(dimensions);
                    }
                }

                if (id > 0 && x < 9 && haveRealDoc)
                {
                    int oldID;
                    int i = 0;
                    // don't step on missing ranges:
                    while (true)
                    {
                        oldID = Random().NextInt(id);
                        if (ranges[oldID][0].isMissing == false)
                        {
                            break;
                        }
                        else if (++i > id)
                        {
                            continue;
                        }
                    }

                    if (x == dimensions * 2)
                    {
                        // Fully identical box (use first box in case current is multivalued but old is not)
                        for (int d = 0; d < dimensions; ++d)
                        {
                            ranges[id][0].SetMin(d, ranges[oldID][0].GetMin(d));
                            ranges[id][0].SetMax(d, ranges[oldID][0].GetMax(d));
                        }

                        if (VERBOSE)
                        {
                            System.@out.Println("  id=" + id + " box=" + DummyArrays.ToString(ranges[id]) + " (same box as doc=" + oldID + ")");
                        }
                    }
                    else
                    {
                        for (int m = 0, even = dimensions % 2; m < dimensions * 2; ++m)
                        {
                            if (x == m)
                            {
                                int d = (int)(Math.Floor(m / 2F));
                                // current could be multivalue but old may not be, so use first box
                                if (even == 0)
                                {
                                    // even is min
                                    ranges[id][0].SetMin(d, ranges[oldID][0].GetMin(d));
                                    if (VERBOSE)
                                    {
                                        System.@out.Println("  id=" + id + " box=" + DummyArrays.ToString(ranges[id]) + " (same min[" + d + "] as doc=" + oldID + ")");
                                    }
                                }
                                else
                                {
                                    // odd is max
                                    ranges[id][0].SetMax(d, ranges[oldID][0].GetMax(d));
                                    if (VERBOSE)
                                    {
                                        System.@out.Println("  id=" + id + " box=" + DummyArrays.ToString(ranges[id]) + " (same max[" + d + "] as doc=" + oldID + ")");
                                    }
                                }
                            }
                        }
                    }
                }
            }

        Verify(ranges);
    }

    private void Verify(Range[][] ranges)
    {
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Else seeds may not reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        // Else we can get O(N^2) merging
        int mbd = iwc.GetMaxBufferedDocs();
        if (mbd != -1 && mbd < ranges.Length / 100)
        {
            iwc.SetMaxBufferedDocs(ranges.Length / 100);
        }

        Org.Apache.Lucene.Store.Directory dir;
        if (ranges.Length > 50000)
        {
            // Avoid slow codecs like SimpleText
            iwc.SetCodec(TestUtil.GetDefaultCodec());
            dir = NewFSDirectory(CreateTempDir(GetType().GetSimpleName()));
        }
        else
        {
            dir = NewDirectory();
        }

        HashSet<int> deleted = new HashSet();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        for (int id = 0; id < ranges.Length; ++id)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "" + id, Field.Store.NO));
            doc.Add(new NumericDocValuesField("id", id));
            if (ranges[id][0].isMissing == false)
            {
                for (int n = 0; n < ranges[id].Length; ++n)
                {
                    AddRange(doc, ranges[id][n]);
                }
            }

            w.AddDocument(doc);
            if (id > 0 && Random().NextInt(100) == 1)
            {
                int idToDelete = Random().NextInt(id);
                w.DeleteDocuments(new Term("id", "" + idToDelete));
                deleted.Add(idToDelete);
                if (VERBOSE)
                {
                    System.@out.Println("  delete id=" + idToDelete);
                }
            }
        }

        if (Random().NextBoolean())
        {
            w.ForceMerge(1);
        }

        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        int dimensions = ranges[0][0].NumDimensions();
        int iters = AtLeast(25);
        Bits liveDocs = MultiBits.GetLiveDocs(s.GetIndexReader());
        int maxDoc = s.GetIndexReader().MaxDoc();
        for (int iter = 0; iter < iters; ++iter)
        {
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: iter=" + iter + " s=" + s);
            }

            // occasionally test open ended bounding ranges
            Range queryRange = NextRange(dimensions);
            int rv = Random().NextInt(4);
            Query query;
            Range.QueryType queryType;
            if (rv == 0)
            {
                queryType = Range.QueryType.INTERSECTS;
                query = NewIntersectsQuery(queryRange);
            }
            else if (rv == 1)
            {
                queryType = Range.QueryType.CONTAINS;
                query = NewContainsQuery(queryRange);
            }
            else if (rv == 2)
            {
                queryType = Range.QueryType.WITHIN;
                query = NewWithinQuery(queryRange);
            }
            else
            {
                queryType = Range.QueryType.CROSSES;
                query = NewCrossesQuery(queryRange);
            }

            if (VERBOSE)
            {
                System.@out.Println("  query=" + query);
            }

            FixedBitSet hits = s.Search(query, FixedBitSetCollector.CreateManager(maxDoc));
            NumericDocValues docIDToID = MultiDocValues.GetNumericValues(r, "id");
            for (int docID = 0; docID < maxDoc; ++docID)
            {
                AssertEquals(docID, docIDToID.NextDoc());
                int id = (int)(docIDToID.LongValue());
                bool expected;
                if (liveDocs != null && liveDocs[docID] == false)
                {
                    // document is deleted
                    expected = false;
                }
                else if (ranges[id][0].isMissing)
                {
                    expected = false;
                }
                else
                {
                    expected = ExpectedResult(queryRange, ranges[id], queryType);
                }

                if (hits[docID] != expected)
                {
                    StringBuilder b = new StringBuilder();
                    b.Append("FAIL (iter ").Append(iter).Append("): ");
                    if (expected == true)
                    {
                        b.Append("id=").Append(id).Append(ranges[id].Length > 1 ? " (MultiValue) " : " ").Append("should match but did not\n");
                    }
                    else
                    {
                        b.Append("id=").Append(id).Append(" should not match but did\n");
                    }

                    b.Append(" queryRange=").Append(queryRange).Append("\n");
                    b.Append(" box").Append((ranges[id].Length > 1) ? "es=" : "=").Append(ranges[id][0]);
                    for (int n = 1; n < ranges[id].Length; ++n)
                    {
                        b.Append(", ");
                        b.Append(ranges[id][n]);
                    }

                    b.Append("\n queryType=").Append(queryType).Append("\n");
                    b.Append(" deleted?=").Append(liveDocs != null && liveDocs[docID] == false);
                    Fail("wrong hit (first of possibly more):\n\n" + b);
                }
            }
        }

        IOUtils.Dispose(r, dir);
    }

    protected virtual void AddRange(Org.Apache.Lucene.Document.Document doc, Range box)
    {
        doc.Add(NewRangeField(box));
    }

    protected virtual bool ExpectedResult(Range queryRange, Range[] range, Range.QueryType queryType)
    {
        for (int i = 0; i < range.Length; ++i)
        {
            if (ExpectedBBoxQueryResult(queryRange, range[i], queryType) == true)
            {
                return true;
            }
        }

        return false;
    }

    protected virtual bool ExpectedBBoxQueryResult(Range queryRange, Range range, Range.QueryType queryType)
    {
        if (queryRange.IsEqual(range) && queryType != Range.QueryType.CROSSES)
        {
            return true;
        }

        Range.QueryType relation = range.Relate(queryRange);
        if (queryType == Range.QueryType.INTERSECTS)
        {
            return relation != null;
        }
        else if (queryType == Range.QueryType.CROSSES)
        {
            // by definition, RangeFields that CONTAIN the query are also considered to cross
            return relation == queryType || relation == Range.QueryType.CONTAINS;
        }

        return relation == queryType;
    }

    /// <summary>
    /// base class for range verification
    /// </summary>
    protected abstract class Range
    {
        protected bool isMissing = false;
        /// <summary>
        /// supported query relations
        /// </summary>
        protected enum QueryType
        {
            INTERSECTS,
            WITHIN,
            CONTAINS,
            CROSSES
        }

        protected abstract int NumDimensions();
        protected abstract object GetMin(int dim);
        protected abstract void SetMin(int dim, object val);
        protected abstract object GetMax(int dim);
        protected abstract void SetMax(int dim, object val);
        protected abstract bool IsEqual(Range other);
        protected abstract bool IsDisjoint(Range other);
        protected abstract bool IsWithin(Range other);
        protected abstract bool Contains(Range other);
        protected virtual Org.Apache.Lucene.Document.RangeFieldQuery.QueryType Relate(Range other)
        {
            if (IsDisjoint(other))
            {
                // if disjoint; return null:
                return null;
            }
            else if (IsWithin(other))
            {
                return QueryType.WITHIN;
            }
            else if (Contains(other))
            {
                return QueryType.CONTAINS;
            }

            return QueryType.CROSSES;
        }
    }
}