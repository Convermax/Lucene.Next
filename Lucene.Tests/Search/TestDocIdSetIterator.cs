using static Lucene.Search.DocIdSetIterator;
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

namespace Lucene.Search;
public class TestDocIdSetIterator : LuceneTestCase
{
    public virtual void TestEmpty()
    {
        DocIdSetIterator disi = DocIdSetIterator.Empty();
        AssertEquals(-1, disi.DocID());
        AssertEquals(NO_MORE_DOCS, disi.NextDoc());
        AssertEquals(NO_MORE_DOCS, disi.DocID());
        disi = DocIdSetIterator.Empty();
        AssertEquals(-1, disi.DocID());
        AssertEquals(NO_MORE_DOCS, disi.Advance(42));
        AssertEquals(NO_MORE_DOCS, disi.DocID());
    }

    public virtual void TestRangeBasic()
    {
        DocIdSetIterator disi = DocIdSetIterator.Range(5, 8);
        AssertEquals(-1, disi.DocID());
        AssertEquals(5, disi.NextDoc());
        AssertEquals(6, disi.NextDoc());
        AssertEquals(7, disi.NextDoc());
        AssertEquals(NO_MORE_DOCS, disi.NextDoc());
    }

    public virtual void TestInvalidRange()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            DocIdSetIterator.Range(5, 4);
        }));
    }

    public virtual void TestInvalidRangeMin()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            DocIdSetIterator.Range(-1, 4);
        }));
    }

    public virtual void TestEmptyRange()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            DocIdSetIterator.Range(7, 7);
        }));
    }

    public virtual void TestRangeAdvance()
    {
        DocIdSetIterator disi = DocIdSetIterator.Range(5, 20);
        AssertEquals(-1, disi.DocID());
        AssertEquals(5, disi.NextDoc());
        AssertEquals(17, disi.Advance(17));
        AssertEquals(18, disi.NextDoc());
        AssertEquals(19, disi.NextDoc());
        AssertEquals(NO_MORE_DOCS, disi.NextDoc());
    }

    public virtual void TestIntoBitset()
    {
        for (int i = 0; i < 10; i++)
        {
            int max = 1 + Random().NextInt(500);
            DocIdSetIterator expectedDisi;
            DocIdSetIterator actualDisi;
            if ((i & 1) == 0)
            {
                int min = Random().NextInt(max);
                expectedDisi = DocIdSetIterator.Range(min, max);
                actualDisi = DocIdSetIterator.Range(min, max);
            }
            else
            {
                expectedDisi = DocIdSetIterator.All(max);
                actualDisi = DocIdSetIterator.All(max);
            }

            FixedBitSet expected = new FixedBitSet(max * 2);
            FixedBitSet actual = new FixedBitSet(max * 2);
            int doc = -1;
            expectedDisi.NextDoc();
            actualDisi.NextDoc();
            while (doc != NO_MORE_DOCS)
            {
                int r = Random().NextInt(3);
                switch (r)
                {
                    case 0:
                    {
                        expectedDisi.NextDoc();
                        actualDisi.NextDoc();
                        break;
                    }

                    case 1:
                    {
                        int jump = expectedDisi.DocID() + Random().NextInt(5);
                        expectedDisi.Advance(jump);
                        actualDisi.Advance(jump);
                        break;
                    }

                    case 2:
                    {
                        expected.Clear();
                        actual.Clear();
                        int upTo = Random().NextBoolean() ? expectedDisi.DocID() - 1 : expectedDisi.DocID() + Random().NextInt(5);
                        int offset = expectedDisi.DocID() - Random().NextInt(max);
                        // use the default impl of intoBitSet
                        new FilterDocIdSetIterator(expectedDisi).IntoBitSet(upTo, expected, offset);
                        actualDisi.IntoBitSet(upTo, actual, offset);
                        AssertArrayEquals(expected.GetBits(), actual.GetBits());
                        break;
                    }
                }

                AssertEquals(expectedDisi.DocID(), actualDisi.DocID());
                doc = expectedDisi.DocID();
            }
        }
    }

    public virtual void TestIntoArray()
    {
        DocIdSetIterator disi = DocIdSetIterator.Range(5, 20);
        AssertEquals(5, disi.NextDoc());

        // Stops when the array is full and leaves the iterator on the first doc that was not copied.
        int[] docs = new int[4];
        AssertEquals(4, disi.IntoArray(20, docs));
        AssertArrayEquals(new int[] { 5, 6, 7, 8 }, docs);
        AssertEquals(9, disi.DocID());

        // Stops on upTo, which is exclusive.
        AssertEquals(2, disi.IntoArray(11, docs));
        AssertEquals(9, docs[0]);
        AssertEquals(10, docs[1]);
        AssertEquals(11, disi.DocID());

        // No doc left below upTo.
        AssertEquals(0, disi.IntoArray(11, docs));
        AssertEquals(11, disi.DocID());

        docs = new int[16];
        AssertEquals(9, disi.IntoArray(NO_MORE_DOCS, docs));
        AssertEquals(NO_MORE_DOCS, disi.DocID());
        AssertEquals(0, disi.IntoArray(NO_MORE_DOCS, docs));
    }

    public virtual void TestDocIDRunEndAll()
    {
        DocIdSetIterator it = DocIdSetIterator.All(13);
        AssertEquals(0, it.NextDoc());
        AssertEquals(13, it.DocIDRunEnd());
        AssertEquals(10, it.Advance(10));
        AssertEquals(13, it.DocIDRunEnd());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.Advance(13));
    }

    public virtual void TestDocIDRunEndRange()
    {
        DocIdSetIterator it = DocIdSetIterator.Range(4, 13);
        AssertEquals(4, it.NextDoc());
        AssertEquals(13, it.DocIDRunEnd());
        AssertEquals(10, it.Advance(10));
        AssertEquals(13, it.DocIDRunEnd());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.Advance(13));
    }
}