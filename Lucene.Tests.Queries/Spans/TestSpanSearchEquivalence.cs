using static Lucene.Queries.Spans.SpanTestUtil;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Search;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Spans;
public class TestSpanSearchEquivalence : SearchEquivalenceTestBase
{
    // TODO: we could go a little crazy for a lot of these,
    // but these are just simple minimal cases in case something
    // goes horribly wrong. Put more intense tests elsewhere.
    /// <summary>
    /// SpanTermQuery(A) = TermQuery(A)
    /// </summary>
    public virtual void TestSpanTermVersusTerm()
    {
        Term t1 = RandomTerm();
        AssertSameScores(new TermQuery(t1), SpanQuery(new SpanTermQuery(t1)));
    }

    /// <summary>
    /// SpanOrQuery(A) = SpanTermQuery(A)
    /// </summary>
    public virtual void TestSpanOrVersusTerm()
    {
        Term t1 = RandomTerm();
        SpanQuery term = SpanQuery(new SpanTermQuery(t1));
        AssertSameSet(SpanQuery(new SpanOrQuery(term)), term);
    }

    /// <summary>
    /// SpanOrQuery(A, A) = SpanTermQuery(A)
    /// </summary>
    public virtual void TestSpanOrDoubleVersusTerm()
    {
        Term t1 = RandomTerm();
        SpanQuery term = SpanQuery(new SpanTermQuery(t1));
        AssertSameSet(SpanQuery(new SpanOrQuery(term, term)), term);
    }

    /// <summary>
    /// SpanOrQuery(A, B) = (A B)
    /// </summary>
    public virtual void TestSpanOrVersusBooleanTerm()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        BooleanQuery.Builder q1 = new BooleanQuery.Builder();
        q1.Add(new TermQuery(t1), Occur.SHOULD);
        q1.Add(new TermQuery(t2), Occur.SHOULD);
        SpanQuery q2 = SpanQuery(new SpanOrQuery(SpanQuery(new SpanTermQuery(t1)), SpanQuery(new SpanTermQuery(t2))));
        AssertSameSet(q1.Build(), q2);
    }

    /// <summary>
    /// SpanOrQuery(SpanNearQuery[A B], SpanNearQuery[C D]) = (SpanNearQuery[A B], SpanNearQuery[C D])
    /// </summary>
    public virtual void TestSpanOrVersusBooleanNear()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        Term t3 = RandomTerm();
        Term t4 = RandomTerm();
        SpanQuery near1 = SpanQuery(new SpanNearQuery(new SpanQuery[] { SpanQuery(new SpanTermQuery(t1)), SpanQuery(new SpanTermQuery(t2)) }, 10, Random().NextBoolean()));
        SpanQuery near2 = SpanQuery(new SpanNearQuery(new SpanQuery[] { SpanQuery(new SpanTermQuery(t3)), SpanQuery(new SpanTermQuery(t4)) }, 10, Random().NextBoolean()));
        BooleanQuery.Builder q1 = new BooleanQuery.Builder();
        q1.Add(near1, Occur.SHOULD);
        q1.Add(near2, Occur.SHOULD);
        SpanQuery q2 = SpanQuery(new SpanOrQuery(near1, near2));
        AssertSameSet(q1.Build(), q2);
    }

    /// <summary>
    /// SpanNotQuery(A, B) ⊆ SpanTermQuery(A)
    /// </summary>
    public virtual void TestSpanNotVersusSpanTerm()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        AssertSubsetOf(SpanQuery(new SpanNotQuery(SpanQuery(new SpanTermQuery(t1)), SpanQuery(new SpanTermQuery(t2)))), SpanQuery(new SpanTermQuery(t1)));
    }

    /// <summary>
    /// SpanNotQuery(A, [B C]) ⊆ SpanTermQuery(A)
    /// </summary>
    public virtual void TestSpanNotNearVersusSpanTerm()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        Term t3 = RandomTerm();
        SpanQuery near = SpanQuery(new SpanNearQuery(new SpanQuery[] { SpanQuery(new SpanTermQuery(t2)), SpanQuery(new SpanTermQuery(t3)) }, 10, Random().NextBoolean()));
        AssertSubsetOf(SpanQuery(new SpanNotQuery(SpanQuery(new SpanTermQuery(t1)), near)), SpanQuery(new SpanTermQuery(t1)));
    }

    /// <summary>
    /// SpanNotQuery([A B], C) ⊆ SpanNearQuery([A B])
    /// </summary>
    public virtual void TestSpanNotVersusSpanNear()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        Term t3 = RandomTerm();
        SpanQuery near = SpanQuery(new SpanNearQuery(new SpanQuery[] { SpanQuery(new SpanTermQuery(t1)), SpanQuery(new SpanTermQuery(t2)) }, 10, Random().NextBoolean()));
        AssertSubsetOf(SpanQuery(new SpanNotQuery(near, SpanQuery(new SpanTermQuery(t3)))), near);
    }

    /// <summary>
    /// SpanNotQuery([A B], [C D]) ⊆ SpanNearQuery([A B])
    /// </summary>
    public virtual void TestSpanNotNearVersusSpanNear()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        Term t3 = RandomTerm();
        Term t4 = RandomTerm();
        SpanQuery near1 = SpanQuery(new SpanNearQuery(new SpanQuery[] { SpanQuery(new SpanTermQuery(t1)), SpanQuery(new SpanTermQuery(t2)) }, 10, Random().NextBoolean()));
        SpanQuery near2 = SpanQuery(new SpanNearQuery(new SpanQuery[] { SpanQuery(new SpanTermQuery(t3)), SpanQuery(new SpanTermQuery(t4)) }, 10, Random().NextBoolean()));
        AssertSubsetOf(SpanQuery(new SpanNotQuery(near1, near2)), near1);
    }

    /// <summary>
    /// SpanFirstQuery(A, 10) ⊆ SpanTermQuery(A)
    /// </summary>
    public virtual void TestSpanFirstVersusSpanTerm()
    {
        Term t1 = RandomTerm();
        AssertSubsetOf(SpanQuery(new SpanFirstQuery(SpanQuery(new SpanTermQuery(t1)), 10)), SpanQuery(new SpanTermQuery(t1)));
    }

    /// <summary>
    /// SpanNearQuery([A, B], 0, true) = "A B"
    /// </summary>
    public virtual void TestSpanNearVersusPhrase()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        SpanQuery q1 = SpanQuery(new SpanNearQuery(subquery, 0, true));
        PhraseQuery q2 = new PhraseQuery(t1.Field(), t1.Bytes(), t2.Bytes());
        if (t1.Equals(t2))
        {
            AssertSameSet(q1, q2);
        }
        else
        {
            AssertSameScores(q1, q2);
        }
    }

    /// <summary>
    /// SpanNearQuery([A, B], ∞, false) = +A +B
    /// </summary>
    public virtual void TestSpanNearVersusBooleanAnd()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        SpanQuery q1 = SpanQuery(new SpanNearQuery(subquery, int.MaxValue, false));
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(new TermQuery(t1), Occur.MUST);
        q2.Add(new TermQuery(t2), Occur.MUST);
        AssertSameSet(q1, q2.Build());
    }

    /// <summary>
    /// SpanNearQuery([A B], 0, false) ⊆ SpanNearQuery([A B], 1, false)
    /// </summary>
    public virtual void TestSpanNearVersusSloppySpanNear()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        SpanQuery q1 = SpanQuery(new SpanNearQuery(subquery, 0, false));
        SpanQuery q2 = SpanQuery(new SpanNearQuery(subquery, 1, false));
        AssertSubsetOf(q1, q2);
    }

    /// <summary>
    /// SpanNearQuery([A B], 3, true) ⊆ SpanNearQuery([A B], 3, false)
    /// </summary>
    public virtual void TestSpanNearInOrderVersusOutOfOrder()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        SpanQuery q1 = SpanQuery(new SpanNearQuery(subquery, 3, true));
        SpanQuery q2 = SpanQuery(new SpanNearQuery(subquery, 3, false));
        AssertSubsetOf(q1, q2);
    }

    /// <summary>
    /// SpanNearQuery([A B], N, false) ⊆ SpanNearQuery([A B], N+1, false)
    /// </summary>
    public virtual void TestSpanNearIncreasingSloppiness()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        for (int i = 0; i < 10; i++)
        {
            SpanQuery q1 = SpanQuery(new SpanNearQuery(subquery, i, false));
            SpanQuery q2 = SpanQuery(new SpanNearQuery(subquery, i + 1, false));
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// SpanNearQuery([A B C], N, false) ⊆ SpanNearQuery([A B C], N+1, false)
    /// </summary>
    public virtual void TestSpanNearIncreasingSloppiness3()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        Term t3 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2)),
            SpanQuery(new SpanTermQuery(t3))
        };
        for (int i = 0; i < 10; i++)
        {
            SpanQuery q1 = SpanQuery(new SpanNearQuery(subquery, i, false));
            SpanQuery q2 = SpanQuery(new SpanNearQuery(subquery, i + 1, false));
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// SpanNearQuery([A B], N, true) ⊆ SpanNearQuery([A B], N+1, true)
    /// </summary>
    public virtual void TestSpanNearIncreasingOrderedSloppiness()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        for (int i = 0; i < 10; i++)
        {
            SpanQuery q1 = SpanQuery(new SpanNearQuery(subquery, i, false));
            SpanQuery q2 = SpanQuery(new SpanNearQuery(subquery, i + 1, false));
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// SpanNearQuery([A B C], N, true) ⊆ SpanNearQuery([A B C], N+1, true)
    /// </summary>
    public virtual void TestSpanNearIncreasingOrderedSloppiness3()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        Term t3 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2)),
            SpanQuery(new SpanTermQuery(t3))
        };
        for (int i = 0; i < 10; i++)
        {
            SpanQuery q1 = SpanQuery(new SpanNearQuery(subquery, i, true));
            SpanQuery q2 = SpanQuery(new SpanNearQuery(subquery, i + 1, true));
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// SpanPositionRangeQuery(A, M, N) ⊆ TermQuery(A)
    /// </summary>
    public virtual void TestSpanRangeTerm()
    {
        Term t1 = RandomTerm();
        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j < 5; j++)
            {
                Query q1 = SpanQuery(new SpanPositionRangeQuery(SpanQuery(new SpanTermQuery(t1)), i, i + j));
                Query q2 = new TermQuery(t1);
                AssertSubsetOf(q1, q2);
            }
        }
    }

    /// <summary>
    /// SpanPositionRangeQuery(A, M, N) ⊆ SpanFirstQuery(A, M, N+1)
    /// </summary>
    public virtual void TestSpanRangeTermIncreasingEnd()
    {
        Term t1 = RandomTerm();
        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j < 5; j++)
            {
                Query q1 = SpanQuery(new SpanPositionRangeQuery(SpanQuery(new SpanTermQuery(t1)), i, i + j));
                Query q2 = SpanQuery(new SpanPositionRangeQuery(SpanQuery(new SpanTermQuery(t1)), i, i + j + 1));
                AssertSubsetOf(q1, q2);
            }
        }
    }

    /// <summary>
    /// SpanPositionRangeQuery(A, 0, ∞) = TermQuery(A)
    /// </summary>
    public virtual void TestSpanRangeTermEverything()
    {
        Term t1 = RandomTerm();
        Query q1 = SpanQuery(new SpanPositionRangeQuery(SpanQuery(new SpanTermQuery(t1)), 0, int.MaxValue));
        Query q2 = new TermQuery(t1);
        AssertSameSet(q1, q2);
    }

    /// <summary>
    /// SpanPositionRangeQuery([A B], M, N) ⊆ SpanNearQuery([A B])
    /// </summary>
    public virtual void TestSpanRangeNear()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        SpanQuery nearQuery = SpanQuery(new SpanNearQuery(subquery, 10, true));
        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j < 5; j++)
            {
                Query q1 = SpanQuery(new SpanPositionRangeQuery(nearQuery, i, i + j));
                Query q2 = nearQuery;
                AssertSubsetOf(q1, q2);
            }
        }
    }

    /// <summary>
    /// SpanPositionRangeQuery([A B], M, N) ⊆ SpanFirstQuery([A B], M, N+1)
    /// </summary>
    public virtual void TestSpanRangeNearIncreasingEnd()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        SpanQuery nearQuery = SpanQuery(new SpanNearQuery(subquery, 10, true));
        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j < 5; j++)
            {
                Query q1 = SpanQuery(new SpanPositionRangeQuery(nearQuery, i, i + j));
                Query q2 = SpanQuery(new SpanPositionRangeQuery(nearQuery, i, i + j + 1));
                AssertSubsetOf(q1, q2);
            }
        }
    }

    /// <summary>
    /// SpanPositionRangeQuery([A B], ∞) = SpanNearQuery([A B])
    /// </summary>
    public virtual void TestSpanRangeNearEverything()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        SpanQuery nearQuery = SpanQuery(new SpanNearQuery(subquery, 10, true));
        Query q1 = SpanQuery(new SpanPositionRangeQuery(nearQuery, 0, int.MaxValue));
        Query q2 = nearQuery;
        AssertSameSet(q1, q2);
    }

    /// <summary>
    /// SpanFirstQuery(A, N) ⊆ TermQuery(A)
    /// </summary>
    public virtual void TestSpanFirstTerm()
    {
        Term t1 = RandomTerm();
        for (int i = 0; i < 10; i++)
        {
            Query q1 = SpanQuery(new SpanFirstQuery(SpanQuery(new SpanTermQuery(t1)), i));
            Query q2 = new TermQuery(t1);
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// SpanFirstQuery(A, N) ⊆ SpanFirstQuery(A, N+1)
    /// </summary>
    public virtual void TestSpanFirstTermIncreasing()
    {
        Term t1 = RandomTerm();
        for (int i = 0; i < 10; i++)
        {
            Query q1 = SpanQuery(new SpanFirstQuery(SpanQuery(new SpanTermQuery(t1)), i));
            Query q2 = SpanQuery(new SpanFirstQuery(SpanQuery(new SpanTermQuery(t1)), i + 1));
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// SpanFirstQuery(A, ∞) = TermQuery(A)
    /// </summary>
    public virtual void TestSpanFirstTermEverything()
    {
        Term t1 = RandomTerm();
        Query q1 = SpanQuery(new SpanFirstQuery(SpanQuery(new SpanTermQuery(t1)), int.MaxValue));
        Query q2 = new TermQuery(t1);
        AssertSameSet(q1, q2);
    }

    /// <summary>
    /// SpanFirstQuery([A B], N) ⊆ SpanNearQuery([A B])
    /// </summary>
    public virtual void TestSpanFirstNear()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        SpanQuery nearQuery = SpanQuery(new SpanNearQuery(subquery, 10, true));
        for (int i = 0; i < 10; i++)
        {
            Query q1 = SpanQuery(new SpanFirstQuery(nearQuery, i));
            Query q2 = nearQuery;
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// SpanFirstQuery([A B], N) ⊆ SpanFirstQuery([A B], N+1)
    /// </summary>
    public virtual void TestSpanFirstNearIncreasing()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        SpanQuery nearQuery = SpanQuery(new SpanNearQuery(subquery, 10, true));
        for (int i = 0; i < 10; i++)
        {
            Query q1 = SpanQuery(new SpanFirstQuery(nearQuery, i));
            Query q2 = SpanQuery(new SpanFirstQuery(nearQuery, i + 1));
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// SpanFirstQuery([A B], ∞) = SpanNearQuery([A B])
    /// </summary>
    public virtual void TestSpanFirstNearEverything()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        SpanQuery nearQuery = SpanQuery(new SpanNearQuery(subquery, 10, true));
        Query q1 = SpanQuery(new SpanFirstQuery(nearQuery, int.MaxValue));
        Query q2 = nearQuery;
        AssertSameSet(q1, q2);
    }

    /// <summary>
    /// SpanWithinQuery(A, B) ⊆ SpanNearQuery(A)
    /// </summary>
    public virtual void TestSpanWithinVsNear()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        SpanQuery nearQuery = SpanQuery(new SpanNearQuery(subquery, 10, true));
        Term t3 = RandomTerm();
        SpanQuery termQuery = SpanQuery(new SpanTermQuery(t3));
        Query q1 = SpanQuery(new SpanWithinQuery(nearQuery, termQuery));
        AssertSubsetOf(q1, termQuery);
    }

    /// <summary>
    /// SpanWithinQuery(A, B) = SpanContainingQuery(A, B)
    /// </summary>
    public virtual void TestSpanWithinVsContaining()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        SpanQuery[] subquery = new SpanQuery[]
        {
            SpanQuery(new SpanTermQuery(t1)),
            SpanQuery(new SpanTermQuery(t2))
        };
        SpanQuery nearQuery = SpanQuery(new SpanNearQuery(subquery, 10, true));
        Term t3 = RandomTerm();
        SpanQuery termQuery = SpanQuery(new SpanTermQuery(t3));
        Query q1 = SpanQuery(new SpanWithinQuery(nearQuery, termQuery));
        Query q2 = SpanQuery(new SpanContainingQuery(nearQuery, termQuery));
        AssertSameSet(q1, q2);
    }
}