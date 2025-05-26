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

namespace Org.Apache.Lucene.Search;
internal class ScorerUtil
{
    internal static long CostWithMinShouldMatch(LongStream costs, int numScorers, int minShouldMatch)
    {
        // the idea here is the following: a boolean query c1,c2,...cn with minShouldMatch=m
        // could be rewritten to:
        // (c1 AND (c2..cn|msm=m-1)) OR (!c1 AND (c2..cn|msm=m))
        // if we assume that clauses come in ascending cost, then
        // the cost of the first part is the cost of c1 (because the cost of a conjunction is
        // the cost of the least costly clause)
        // the cost of the second part is the cost of finding m matches among the c2...cn
        // remaining clauses
        // since it is a disjunction overall, the total cost is the sum of the costs of these
        // two parts
        // If we recurse infinitely, we find out that the cost of a msm query is the sum of the
        // costs of the num_scorers - minShouldMatch + 1 least costly scorers
        PriorityQueue<long> pq = new AnonymousPriorityQueue(numScorers - minShouldMatch + 1);
        costs.ForEach(pq.InsertWithOverflow());
        return StreamSupport.Stream(pq.Spliterator(), false).MapToLong(Number.LongValue()).Sum();
    }

    private sealed class AnonymousPriorityQueue : PriorityQueue<long>
    {
        protected override bool LessThan(long a, long b)
        {
            return a > b;
        }
    }
}