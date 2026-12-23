using Lucene.Search;
using Lucene.Util;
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

namespace Lucene.Tests.Search;
/// <summary>
/// Base test class for {@link DocIdStream} implementations.
///
/// <p>It checks that streams return the expected doc IDs in order however they are consumed: via
/// {@link DocIdStream#forEach}, {@link DocIdStream#count}, {@link DocIdStream#intoArray} or {@link
/// DocIdStream#intoBitSet}, with or without an {@code upTo} bound, and in any mix of these. If the
/// stream supports {@link DocIdStream#fork() forking}, it also checks that forks can be consumed
/// independently of each other and of the stream they were forked from.
/// </summary>
public abstract class BaseDocIdStreamTestCase : LuceneTestCase
{
    /// <summary>
    /// Exclusive upper bound for doc IDs, and for the range of doc IDs covered by streams under test.
    /// {@link DocIdStream#intoBitSet} is tested with an offset of {@code 0} and a bit set of this
    /// size.
    /// </summary>
    protected static readonly int MAX_DOC = 1 << 16;

    /// <summary>
    /// Return random doc IDs that the stream under test can hold, in strictly increasing order and
    /// between {@code 0} inclusive and {@link #MAX_DOC} exclusive.
    /// </summary>
    protected abstract int[] RandomDocs();

    /// <summary>
    /// Return a new stream over the given doc IDs, which were returned by {@link #randomDocs()}. Doc
    /// IDs that the stream covers must be less than {@link #MAX_DOC}.
    /// </summary>
    protected abstract DocIdStream NewStream(int[] docs);

    public virtual void TestForEach()
    {
        for (int iter = 0; iter < 10; ++iter)
        {
            int[] docs = RandomDocs();
            DocIdStream stream = NewStream(docs);
            IList<int> actual = new List<int>();
            stream.ForEach(actual.Add);
            AssertEquals(ToList(docs, 0, docs.Length), actual);
            AssertFalse(stream.MayHaveRemaining());
        }
    }

    public virtual void TestCount()
    {
        for (int iter = 0; iter < 10; ++iter)
        {
            int[] docs = RandomDocs();
            DocIdStream stream = NewStream(docs);
            AssertEquals(docs.Length, stream.Count());
            AssertFalse(stream.MayHaveRemaining());
        }
    }

    public virtual void TestIntoArray()
    {
        for (int iter = 0; iter < 10; ++iter)
        {
            int[] docs = RandomDocs();
            DocIdStream stream = NewStream(docs);
            int[] buffer = new int[TestUtil.NextInt(Random(), 1, 20)];
            IList<int> actual = new List<int>();
            for (int count = stream.IntoArray(buffer); count != 0; count = stream.IntoArray(buffer))
            {
                for (int i = 0; i < count; ++i)
                {
                    actual.Add(buffer[i]);
                }
            }

            AssertEquals(ToList(docs, 0, docs.Length), actual);
            AssertFalse(stream.MayHaveRemaining());
        }
    }

    public virtual void TestIntoBitSet()
    {
        for (int iter = 0; iter < 10; ++iter)
        {
            int[] docs = RandomDocs();
            DocIdStream stream = NewStream(docs);
            FixedBitSet bitSet = new FixedBitSet(MAX_DOC);
            stream.IntoBitSet(DocIdSetIterator.NO_MORE_DOCS, bitSet, 0);
            AssertEquals(ToList(docs, 0, docs.Length), ToList(bitSet));
            AssertFalse(stream.MayHaveRemaining());
        }
    }

    /// <summary>
    /// Consume streams up to random bounds with random methods.
    /// </summary>
    public virtual void TestRandomConsumption()
    {
        for (int iter = 0; iter < 20; ++iter)
        {
            int[] docs = RandomDocs();
            StreamChecker checker = new StreamChecker(NewStream(docs), docs, 0, -1);
            while (checker.Exhausted() == false)
            {
                checker.ConsumeRandomly();
            }
        }
    }

    /// <summary>
    /// Fork streams at random points, and consume the original stream and forks in a random order.
    /// </summary>
    public virtual void TestFork()
    {
        for (int iter = 0; iter < 20; ++iter)
        {
            int[] docs = RandomDocs();
            DocIdStream stream = NewStream(docs);
            StreamChecker original = new StreamChecker(stream, docs, 0, -1);
            // Optionally consume some doc IDs before forking
            for (int i = Random().NextInt(3); i > 0 && original.Exhausted() == false; --i)
            {
                original.ConsumeRandomly();
            }

            StreamChecker firstFork = original.Fork();
            AssumeTrue("This stream doesn't support forking", firstFork != null);

            IList<StreamChecker> checkers = new List<StreamChecker>();
            checkers.Add(original);
            checkers.Add(firstFork);
            while (true)
            {
                IList<StreamChecker> remaining = new List<StreamChecker>();
                foreach (StreamChecker checker1 in checkers)
                {
                    if (checker1.Exhausted() == false)
                    {
                        remaining.Add(checker1);
                    }
                }

                if (remaining.IsEmpty())
                {
                    break;
                }

                StreamChecker checker = remaining[Random().NextInt(remaining.Count)];
                if (checkers.Count < 6 && Random().NextInt(5) == 0)
                {
                    // Forks of forks, or forks of a partially consumed stream
                    StreamChecker fork = checker.Fork();
                    AssertNotNull(fork);
                    checkers.Add(fork);
                }

                checker.ConsumeRandomly();
            }

            // Exhausted streams can be forked too
            StreamChecker exhaustedFork = original.Fork();
            AssertNotNull(exhaustedFork);
            AssertFalse(exhaustedFork.stream.MayHaveRemaining());
            AssertEquals(0, exhaustedFork.stream.Count());
        }
    }

    /// <summary>
    /// Consumes a stream and checks the doc IDs that it returns.
    /// </summary>
    private sealed class StreamChecker
    {
        internal readonly DocIdStream stream;
        private readonly int[] docs;
        // Index of the next doc ID that the stream should return
        private int next;
        private int lastUpTo;

        internal StreamChecker(DocIdStream stream, int[] docs, int next, int lastUpTo)
        {
            this.stream = stream;
            this.docs = docs;
            this.next = next;
            this.lastUpTo = lastUpTo;
        }

        internal bool Exhausted()
        {
            return lastUpTo == DocIdSetIterator.NO_MORE_DOCS;
        }

        internal StreamChecker Fork()
        {
            DocIdStream fork = stream.Fork();
            return fork == null ? null : new StreamChecker(fork, docs, next, lastUpTo);
        }

        /// <summary>
        /// Consume doc IDs below a random bound using a random method, and check them.
        /// </summary>
        internal void ConsumeRandomly()
        {
            if (next < docs.Length)
            {
                AssertTrue(stream.MayHaveRemaining());
            }

            int upTo = NextUpTo();
            int end = next;
            while (end < docs.Length && docs[end] < upTo)
            {
                ++end;
            }

            IList<int> expected = ToList(docs, next, end);
            // Methods that don't take an upTo bound consume all remaining doc IDs
            bool noUpTo = upTo == DocIdSetIterator.NO_MORE_DOCS && Random().NextBoolean();

            switch (Random().NextInt(4))
            {
                case 0:
                    {
                        IList<int> actual = new List<int>();
                        if (noUpTo)
                        {
                            stream.ForEach(actual.Add);
                        }
                        else
                        {
                            stream.ForEach(upTo, actual.Add);
                        }

                        AssertEquals(expected, actual);
                    }

                    break;
                case 1:
                    AssertEquals(expected.Count, noUpTo ? stream.Count() : stream.Count(upTo));
                    break;
                case 2:
                    {
                        int[] buffer = new int[TestUtil.NextInt(Random(), 1, 20)];
                        IList<int> actual = new List<int>();
                        while (true)
                        {
                            int count = noUpTo ? stream.IntoArray(buffer) : stream.IntoArray(upTo, buffer);
                            if (count == 0)
                            {
                                break;
                            }

                            for (int i = 0; i < count; ++i)
                            {
                                actual.Add(buffer[i]);
                            }
                        }

                        AssertEquals(expected, actual);
                    }

                    break;
                case 3:
                    {
                        FixedBitSet bitSet = new FixedBitSet(MAX_DOC);
                        stream.IntoBitSet(upTo, bitSet, 0);
                        AssertEquals(expected, ToList(bitSet));
                    }

                    break;
                default:
                    throw new InvalidOperationException();
            }

            next = end;
            lastUpTo = upTo;
            if (upTo == DocIdSetIterator.NO_MORE_DOCS)
            {
                AssertFalse(stream.MayHaveRemaining());
            }
        }

        /// <summary>
        /// Return a random bound that is greater than the previous one.
        /// </summary>
        private int NextUpTo()
        {
            int bound = Math.Min(MAX_DOC, (docs.Length == 0 ? 0 : docs[docs.Length - 1]) + 10);
            if (lastUpTo >= bound || Random().NextInt(5) == 0)
            {
                return DocIdSetIterator.NO_MORE_DOCS;
            }

            return TestUtil.NextInt(Random(), lastUpTo + 1, bound);
        }
    }

    private static IList<int> ToList(int[] docs, int from, int to)
    {
        IList<int> list = new List<int>();
        for (int i = from; i < to; ++i)
        {
            list.Add(docs[i]);
        }

        return list;
    }

    private static IList<int> ToList(FixedBitSet bitSet)
    {
        IList<int> list = new List<int>();
        BitSetIterator iterator = new BitSetIterator(bitSet, 0L);
        for (int doc = iterator.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iterator.NextDoc())
        {
            list.Add(doc);
        }

        return list;
    }
}
