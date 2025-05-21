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