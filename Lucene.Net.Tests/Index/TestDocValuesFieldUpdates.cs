using static Lucene.Index.NumericDocValuesFieldUpdates;
using Lucene.Search;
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

namespace Lucene.Index;
public class TestDocValuesFieldUpdates : LuceneTestCase
{
    public virtual void TestMergeIterator()
    {
        NumericDocValuesFieldUpdates updates1 = new NumericDocValuesFieldUpdates(0, "test", 6);
        NumericDocValuesFieldUpdates updates2 = new NumericDocValuesFieldUpdates(1, "test", 6);
        NumericDocValuesFieldUpdates updates3 = new NumericDocValuesFieldUpdates(2, "test", 6);
        NumericDocValuesFieldUpdates updates4 = new NumericDocValuesFieldUpdates(2, "test", 6);
        updates1.Add(0, 1);
        updates1.Add(4, 0);
        updates1.Add(1, 4);
        updates1.Add(2, 5);
        updates1.Add(4, 9);
        AssertTrue(updates1.Any());
        updates2.Add(0, 18);
        updates2.Add(1, 7);
        updates2.Add(2, 19);
        updates2.Add(5, 24);
        AssertTrue(updates2.Any());
        updates3.Add(2, 42);
        AssertTrue(updates3.Any());
        AssertFalse(updates4.Any());
        updates1.Finish();
        updates2.Finish();
        updates3.Finish();
        updates4.Finish();
        IList<DocValuesFieldUpdates.Iterator> iterators = DummyArrays.AsList<DocValuesFieldUpdates.Iterator>(updates1.GetEnumerator(), updates2.GetEnumerator(), updates3.GetEnumerator(), updates4.GetEnumerator());
        Collections.Shuffle(iterators, Random());
        DocValuesFieldUpdates.Iterator iterator = DocValuesFieldUpdates.MergedIterator(iterators.ToArray<DocValuesFieldUpdates.Iterator[]>());
        AssertEquals(0, iterator.NextDoc());
        AssertEquals(18, iterator.LongValue());
        AssertEquals(1, iterator.NextDoc());
        AssertEquals(7, iterator.LongValue());
        AssertEquals(2, iterator.NextDoc());
        AssertEquals(42, iterator.LongValue());
        AssertEquals(4, iterator.NextDoc());
        AssertEquals(9, iterator.LongValue());
        AssertEquals(5, iterator.NextDoc());
        AssertEquals(24, iterator.LongValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iterator.NextDoc());
    }

    public virtual void TestUpdateAndResetSameDoc()
    {
        NumericDocValuesFieldUpdates updates = new NumericDocValuesFieldUpdates(0, "test", 2);
        updates.Add(0, 1);
        updates.Reset(0);
        updates.Finish();
        NumericDocValuesFieldUpdates.Iterator iterator = updates.GetEnumerator();
        AssertEquals(0, iterator.NextDoc());
        AssertFalse(iterator.HasValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iterator.NextDoc());
    }

    public virtual void TestUpdateAndResetUpdateSameDoc()
    {
        NumericDocValuesFieldUpdates updates = new NumericDocValuesFieldUpdates(0, "test", 3);
        updates.Add(0, 1);
        updates.Add(0);
        updates.Add(0, 2);
        updates.Finish();
        NumericDocValuesFieldUpdates.Iterator iterator = updates.GetEnumerator();
        AssertEquals(0, iterator.NextDoc());
        AssertTrue(iterator.HasValue());
        AssertEquals(2, iterator.LongValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, iterator.NextDoc());
    }

    public virtual void TestUpdatesAndResetRandom()
    {
        NumericDocValuesFieldUpdates updates = new NumericDocValuesFieldUpdates(0, "test", 10);
        int numUpdates = 10 + Random().NextInt(100);
        int?[] values = new int?[5];
        for (int i = 0; i < 5; i++)
        {
            values[i] = Random().NextBoolean() ? null : Random().NextInt(100);
            if (values[i] == null)
            {
                updates.Reset(i);
            }
            else
            {
                updates.Add(i, values[i].Value);
            }
        }

        for (int i = 0; i < numUpdates; i++)
        {
            int docId = Random().NextInt(5);
            values[docId] = Random().NextBoolean() ? null : Random().NextInt(100);
            if (values[docId] == null)
            {
                updates.Reset(docId);
            }
            else
            {
                updates.Add(docId, values[docId].Value);
            }
        }

        updates.Finish();
        NumericDocValuesFieldUpdates.Iterator iterator = updates.GetEnumerator();
        int idx = 0;
        while (iterator.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            AssertEquals(idx, iterator.DocID());
            if (values[idx] == null)
            {
                AssertFalse(iterator.HasValue());
            }
            else
            {
                AssertTrue(iterator.HasValue());
                AssertEquals<long?>(values[idx], iterator.LongValue());
            }

            idx++;
        }
    }

    public virtual void TestSharedValueUpdates()
    {
        int delGen = Random().NextInt();
        int maxDoc = 1 + Random().NextInt(1000);
        long value = Random().NextLong();
        SingleValueNumericDocValuesFieldUpdates update = new SingleValueNumericDocValuesFieldUpdates(delGen, "foo", maxDoc, value);
        AssertEquals(value, update.LongValue());
        bool?[] values = new bool?[maxDoc];
        bool any = false;
        // sometimes don't reset
        bool noReset = Random().NextBoolean();
        for (int i = 0; i < maxDoc; i++)
        {
            if (Random().NextBoolean())
            {
                values[i] = true;
                any = true;
                update.Add(i, value);
            }
            else if (Random().NextBoolean() && noReset == false)
            {
                values[i] = null;
                any = true;
                update.Reset(i);
            }
            else
            {
                values[i] = false;
            }
        }

        if (noReset == false)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (Rarely())
                {
                    if (values[i] == null)
                    {
                        values[i] = true;
                        update.Add(i, value);
                    }
                    else if (values[i].Value)
                    {
                        values[i] = null;
                        update.Reset(i);
                    }
                }
            }
        }

        update.Finish();
        DocValuesFieldUpdates.Iterator iterator = update.GetEnumerator();
        AssertEquals(any, update.Any());
        AssertEquals(delGen, iterator.DelGen());
        int index = 0;
        while (iterator.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            int doc = iterator.DocID();
            if (index < iterator.DocID())
            {
                for (; index < doc; index++)
                {
                    AssertFalse(values[index].Value);
                }
            }

            if (index == doc)
            {
                if (values[index++] == null)
                {
                    AssertFalse(iterator.HasValue());
                }
                else
                {
                    AssertTrue(iterator.HasValue());
                    AssertEquals(value, iterator.LongValue());
                }
            }
        }
    }
}