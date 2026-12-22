using Lucene.Codecs.Lucene90;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Document;
public class TestSortedSkipperScorerSupplier : LuceneTestCase
{
    /// <summary>
    /// Build a single-segment sorted index with contiguous blocks of numeric doc values and return the
    /// cost for an exact-match query on each value.
    /// </summary>
    /// <param name = "blockSizes">number of docs per value (value i gets blockSizes[i] docs)</param>
    /// <param name = "skipIntervalSize">skip index interval size for the codec</param>
    /// <param name = "reverse">whether the index sort is reversed</param>
    /// <returns>array of costs, one per value</returns>
    private long[] BuildIndexAndGetCosts(int[] blockSizes, int skipIntervalSize, bool reverse)
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(skipIntervalSize))).SetIndexSort(new Sort(new SortField("dv", SortField.Type.LONG, reverse)));
            using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, config))
            {
                // not RandomIndexWriter so we stay deterministic
                for (int i = 0; i < blockSizes.Length; i++)
                {
                    for (int j = 0; j < blockSizes[i]; j++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(NumericDocValuesField.IndexedField("dv", i));
                        iw.AddDocument(doc);
                    }
                }

                iw.ForceMerge(1);
            }

            long[] costs = new long[blockSizes.Length];
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(1, reader.Leaves().Count);
                LeafReaderContext ctx = reader.Leaves().GetFirst();
                IndexSearcher searcher = new IndexSearcher(reader);
                for (int i = 0; i < blockSizes.Length; i++)
                {
                    Query q = NumericDocValuesField.NewSlowRangeQuery("dv", i, i);
                    AssertEquals(blockSizes[i], searcher.Count(q));
                    Query rewritten = searcher.Rewrite(q);
                    Weight weight = rewritten.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1.0F);
                    ScorerSupplier supplier = weight.ScorerSupplier(ctx);
                    costs[i] = supplier.Cost();
                }
            }

            return costs;
        }
    }

    private void AssertCostWithinBounds(long cost, int blockSize, int skipIntervalSize, string label)
    {
        AssertThat(label, cost, GreaterThanOrEqualTo((long)(blockSize)));
        AssertThat(label, cost, LessThanOrEqualTo(blockSize + 2L * skipIntervalSize));
    }

    public virtual void TestCostBothBoundariesExact()
    {
        // Each block is >= skipIntervalSize and has a single value, so the skip index
        // creates one interval per block with exact boundaries on both sides.
        int skipIntervalSize = 16;
        int[] blockSizes = new[]
        {
            32,
            48,
            32
        };
        foreach (bool reverse in new bool[]
        {
            false,
            true
        }

        )
        {
            long[] costs = BuildIndexAndGetCosts(blockSizes, skipIntervalSize, reverse);
            for (int i = 0; i < blockSizes.Length; i++)
            {
                AssertEquals("block " + i + " reverse=" + reverse, blockSizes[i], costs[i]);
            }
        }
    }

    public virtual void TestCostMinInexactMaxExact()
    {
        // Block B (val=1, 8 docs) shares its interval with block A (val=0, 8 docs).
        // The next interval starts with val=2, so the max boundary for val=1 is exact,
        // but the min boundary is inexact (interval also contains val=0).
        int skipIntervalSize = 16;
        int[] blockSizes = new[]
        {
            8,
            8,
            32
        };
        foreach (bool reverse in new bool[]
        {
            false,
            true
        }

        )
        {
            long[] costs = BuildIndexAndGetCosts(blockSizes, skipIntervalSize, reverse);
            AssertCostWithinBounds(costs[1], blockSizes[1], skipIntervalSize, "reverse=" + reverse);
        }
    }

    public virtual void TestCostMinExactMaxInexact()
    {
        // Block B (val=1, 4 docs) starts at its own interval boundary but shares the
        // interval tail with block C (val=2, 12 docs). The min boundary is exact
        // (block A fills prior intervals cleanly), but the max boundary is inexact.
        int skipIntervalSize = 16;
        int[] blockSizes = new[]
        {
            32,
            4,
            12
        };
        foreach (bool reverse in new bool[]
        {
            false,
            true
        }

        )
        {
            long[] costs = BuildIndexAndGetCosts(blockSizes, skipIntervalSize, reverse);
            AssertCostWithinBounds(costs[1], blockSizes[1], skipIntervalSize, "reverse=" + reverse);
        }
    }

    public virtual void TestCostBothBoundariesInexact()
    {
        // Block C (val=2, 4 docs) sits in the middle of an interval that also contains
        // vals 1 and 3, so both boundaries are inexact.
        int skipIntervalSize = 16;
        int[] blockSizes = new[]
        {
            32,
            4,
            4,
            8,
            32
        };
        foreach (bool reverse in new bool[]
        {
            false,
            true
        }

        )
        {
            long[] costs = BuildIndexAndGetCosts(blockSizes, skipIntervalSize, reverse);
            AssertCostWithinBounds(costs[2], blockSizes[2], skipIntervalSize, "reverse=" + reverse);
        }
    }

    public virtual void TestCostWithOversizedNeighborInterval()
    {
        // Block B (val=1, 8 docs) shares its first interval with block A (val=0, 8 docs).
        // Block C (val=2, 64 docs) forms a single oversized interval (docCount >> skipIntervalSize)
        // because all its docs share the same value.
        // The max boundary for val=1 is exact (next interval starts with val=2), so the
        // cost must NOT include the oversized interval's docCount as padding.
        // Without the fix, cost would be 16 + 64 = 80, exceeding the bound of 8 + 32 = 40.
        int skipIntervalSize = 16;
        int[] blockSizes = new[]
        {
            8,
            8,
            64
        };
        foreach (bool reverse in new bool[]
        {
            false,
            true
        }

        )
        {
            long[] costs = BuildIndexAndGetCosts(blockSizes, skipIntervalSize, reverse);
            AssertCostWithinBounds(costs[1], blockSizes[1], skipIntervalSize, "reverse=" + reverse);
        }
    }
}