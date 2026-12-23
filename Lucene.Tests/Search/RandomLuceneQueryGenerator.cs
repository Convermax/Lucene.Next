using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Document;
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

namespace Lucene.Search;
/// <summary>
/// Generates random {@link Query} trees over a {@link FieldSpec} schema for differential oracle
/// testing. Driven by a caller-supplied {@link Random}; a failing seed replays exactly.
/// </summary>
internal class RandomLuceneQueryGenerator
{
    internal static readonly int MAX_DEPTH = 3;

    private readonly Random random;
    private readonly IList<FieldSpec> fields;
    // wide enough for a conjunction to touch every field kind plus a duplicate
    private readonly int maxClauses;

    internal RandomLuceneQueryGenerator(Random random, IList<FieldSpec> fields)
    {
        this.random = random;
        this.fields = fields;
        this.maxClauses = Math.Max(5, fields.Count + 1);
    }

    internal virtual Query Next()
    {
        // bias toward DenseConjunctionBulkScorer (all-FILTER conjunctions) and BooleanScorer's
        // bucketed path (wide flat disjunctions)
        if (random.NextInt(3) == 0)
        {
            return RandomFilterConjunction();
        }

        if (random.NextInt(8) == 0)
        {
            return RandomWideDisjunction();
        }

        return Generate(MAX_DEPTH);
    }

    private Query RandomFilterConjunction()
    {
        int numClauses = TestUtil.NextInt(random, 2, maxClauses);
        BooleanQuery.Builder b = new BooleanQuery.Builder();
        for (int i = 0; i < numClauses; i++)
        {
            b.Add(RandomLeaf(), BooleanClause.Occur.FILTER);
        }

        return b.Build();
    }

    private Query RandomWideDisjunction()
    {
        int numClauses = TestUtil.NextInt(random, 2, 16);
        BooleanQuery.Builder b = new BooleanQuery.Builder();
        for (int i = 0; i < numClauses; i++)
        {
            b.Add(RandomLeaf(), BooleanClause.Occur.SHOULD);
        }

        b.SetMinimumNumberShouldMatch(random.NextInt(3));
        return b.Build();
    }

    private Query Generate(int depth)
    {
        // 30% early-out below the root tapers tree depth
        if (depth == 0 || (depth < MAX_DEPTH && random.NextInt(10) < 3))
        {
            return RandomLeaf();
        }

        return RandomBool(depth);
    }

    private Query RandomBool(int depth)
    {
        int numClauses = TestUtil.NextInt(random, 1, maxClauses);
        BooleanQuery.Builder b = new BooleanQuery.Builder();

        int mustNotCount = 0;
        IList<Query> clauses = new List<Query>(numClauses);
        IList<BooleanClause.Occur> occurs = new List<BooleanClause.Occur>(numClauses);

        for (int i = 0; i < numClauses; i++)
        {
            clauses.Add(Generate(depth - 1));
            occurs.Add(RandomPicks.RandomFrom(random, Enum.GetValues<BooleanClause.Occur>()));
            if (occurs[i] == BooleanClause.Occur.MUST_NOT)
            {
                mustNotCount++;
            }
        }

        if (mustNotCount == numClauses)
        {
            occurs[random.NextInt(numClauses)] = BooleanClause.Occur.FILTER;
        }

        int numShould = 0;
        for (int i = 0; i < numClauses; i++)
        {
            b.Add(clauses[i], occurs[i]);
            if (occurs[i] == BooleanClause.Occur.SHOULD)
            {
                numShould++;
            }
        }

        if (numShould > 0)
        {
            b.SetMinimumNumberShouldMatch(random.NextInt(numShould + 1));
        }

        return b.Build();
    }

    private Query RandomLeaf()
    {
        int roll = random.NextInt(20);
        if (roll == 0)
            return MatchAllDocsQuery.INSTANCE;
        if (roll == 1)
            return MatchNoDocsQuery.INSTANCE;
        if (roll == 2)
            return new ConstantScoreQuery(RandomLeafFromField());
        return RandomLeafFromField();
    }

    private Query RandomLeafFromField()
    {
        FieldSpec f = RandomPicks.RandomFrom(random, fields);
        return f.kind switch
        {
            FieldSpec.FieldKind.INDEXED_KEYWORD => RandomIndexedKeywordLeaf(f),
            FieldSpec.FieldKind.DV_KEYWORD => RandomDvKeywordLeaf(f),
            FieldSpec.FieldKind.DV_NUMERIC => RandomDvNumericLeaf(f),
            FieldSpec.FieldKind.POINT_LONG => RandomPointLongLeaf(f),
            _ => throw new InvalidOperationException()
        };
    }

    private Query RandomIndexedKeywordLeaf(FieldSpec f)
    {
        return (random.NextInt(3)) switch
        {
            0 => new TermQuery(new Term(f.name, RandomTerm(f))),
            1 => RandomTermInSet(f),
            2 => RandomTermRange(f),
            _ => throw new InvalidOperationException()
        };
    }

    private Query RandomTermInSet(FieldSpec f)
    {
        int n = TestUtil.NextInt(random, 1, Math.Min(3, f.terms.Count));
        IList<BytesRef> set = new List<BytesRef>(n);
        for (int i = 0; i < n; i++)
        {
            set.Add(RandomTerm(f));
        }

        return new TermInSetQuery(f.name, set);
    }

    private Query RandomTermRange(FieldSpec f)
    {
        BytesRef lo = RandomTermOrNull(f);
        BytesRef hi = RandomTermOrNull(f);
        if (lo != null && hi != null && lo.CompareTo(hi) > 0)
        {
            BytesRef tmp = lo;
            lo = hi;
            hi = tmp;
        }

        return new TermRangeQuery(f.name, lo, hi, random.NextBoolean(), random.NextBoolean());
    }

    private Query RandomDvKeywordLeaf(FieldSpec f)
    {
        return (random.NextInt(3)) switch
        {
            0 => SortedSetDocValuesField.NewSlowExactQuery(f.name, RandomTerm(f)),
            1 => RandomDvKeywordRangeLeaf(f),
            2 => RandomDvKeywordSetLeaf(f),
            _ => throw new InvalidOperationException()
        };
    }

    private Query RandomDvKeywordRangeLeaf(FieldSpec f)
    {
        BytesRef a = RandomTerm(f);
        BytesRef b = RandomTerm(f);
        bool ordered = a.CompareTo(b) <= 0;
        return SortedSetDocValuesField.NewSlowRangeQuery(f.name, ordered ? a : b, ordered ? b : a, true, true);
    }

    /// <summary>
    /// Picks every other term so there is always an ordinal gap, forcing the non-contiguous ordinal
    /// set iterator whose {@code docIDRunEnd()} had the GH#16450 bug.
    /// </summary>
    private Query RandomDvKeywordSetLeaf(FieldSpec f)
    {
        IList<BytesRef> all = f.terms;
        if (all.Count < 3)
        {
            return SortedSetDocValuesField.NewSlowExactQuery(f.name, RandomTerm(f));
        }

        int start = random.NextInt(2);
        IList<BytesRef> subset = new List<BytesRef>();
        for (int i = start; i < all.Count; i += 2)
        {
            subset.Add(all[i]);
        }

        if (subset.Count < 2)
        {
            subset.Add(all[all.Count - 1]);
        }

        return SortedSetDocValuesField.NewSlowSetQuery(f.name, subset);
    }

    private Query RandomDvNumericLeaf(FieldSpec f)
    {
        if (random.NextBoolean())
        {
            return SortedNumericDocValuesField.NewSlowExactQuery(f.name, RandomLong(f));
        }

        long a = RandomLong(f);
        long b = RandomLong(f);
        return SortedNumericDocValuesField.NewSlowRangeQuery(f.name, Math.Min(a, b), Math.Max(a, b));
    }

    private Query RandomPointLongLeaf(FieldSpec f)
    {
        long a = RandomLong(f);
        long b = RandomLong(f);
        long lo = Math.Min(a, b);
        long hi = Math.Max(a, b);
        Query pointQuery = LongPoint.NewRangeQuery(f.name + "_point", lo, hi);
        Query dvQuery = SortedNumericDocValuesField.NewSlowRangeQuery(f.name + "_dv", lo, hi);
        if (random.NextBoolean())
        {
            return new IndexOrDocValuesQuery(pointQuery, dvQuery);
        }

        return random.NextBoolean() ? pointQuery : dvQuery;
    }

    private BytesRef RandomTerm(FieldSpec f)
    {
        if (random.NextInt(5) == 0 || f.terms.Count == 0)
        {
            return new BytesRef("zzz_outside_" + random.NextInt(100));
        }

        return RandomPicks.RandomFrom(random, f.terms);
    }

    private BytesRef RandomTermOrNull(FieldSpec f)
    {
        return random.NextInt(5) == 0 ? null : RandomTerm(f);
    }

    private long RandomLong(FieldSpec f)
    {
        if (random.NextInt(5) == 0)
        {
            return f.maxValue + TestUtil.NextInt(random, 1, 10);
        }

        return TestUtil.NextLong(random, f.minValue, f.maxValue);
    }
}
