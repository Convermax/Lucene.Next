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

namespace Lucene.Index;
public class TestFieldUpdatesBuffer : LuceneTestCase
{
    public virtual void TestBasics()
    {
        Counter counter = Counter.NewCounter();
        DocValuesUpdate.NumericDocValuesUpdate update = new DocValuesUpdate.NumericDocValuesUpdate(new Term("id", "1"), "age", 6);
        FieldUpdatesBuffer buffer = new FieldUpdatesBuffer(counter, update, 15);
        buffer.AddUpdate(new Term("id", "10"), 6, 15);
        AssertTrue(buffer.HasSingleValue());
        buffer.AddUpdate(new Term("id", "8"), 12, 15);
        AssertFalse(buffer.HasSingleValue());
        buffer.AddUpdate(new Term("some_other_field", "8"), 13, 17);
        AssertFalse(buffer.HasSingleValue());
        buffer.AddUpdate(new Term("id", "8"), 12, 16);
        AssertFalse(buffer.HasSingleValue());
        AssertTrue(buffer.IsNumeric());
        AssertEquals(13, buffer.GetMaxNumeric());
        AssertEquals(6, buffer.GetMinNumeric());
        buffer.Finish();
        FieldUpdatesBuffer.BufferedUpdateIterator iterator = buffer.GetEnumerator();
        FieldUpdatesBuffer.BufferedUpdate value = iterator.Next();
        AssertNotNull(value);
        AssertEquals("id", value.termField);
        AssertEquals("1", value.termValue.Utf8ToString());
        AssertEquals(6, value.numericValue);
        AssertEquals(15, value.docUpTo);
        value = iterator.Next();
        AssertNotNull(value);
        AssertEquals("id", value.termField);
        AssertEquals("10", value.termValue.Utf8ToString());
        AssertEquals(6, value.numericValue);
        AssertEquals(15, value.docUpTo);
        value = iterator.Next();
        AssertNotNull(value);
        AssertEquals("id", value.termField);
        AssertEquals("8", value.termValue.Utf8ToString());
        AssertEquals(12, value.numericValue);
        AssertEquals(15, value.docUpTo);
        value = iterator.Next();
        AssertNotNull(value);
        AssertEquals("some_other_field", value.termField);
        AssertEquals("8", value.termValue.Utf8ToString());
        AssertEquals(13, value.numericValue);
        AssertEquals(17, value.docUpTo);
        value = iterator.Next();
        AssertNotNull(value);
        AssertEquals("id", value.termField);
        AssertEquals("8", value.termValue.Utf8ToString());
        AssertEquals(12, value.numericValue);
        AssertEquals(16, value.docUpTo);
        AssertNull(iterator.Next());
    }

    public virtual void TestUpdateShareValues()
    {
        Counter counter = Counter.NewCounter();
        int intValue = Random().NextInt();
        bool valueForThree = Random().NextBoolean();
        DocValuesUpdate.NumericDocValuesUpdate update = new DocValuesUpdate.NumericDocValuesUpdate(new Term("id", "0"), "enabled", intValue);
        FieldUpdatesBuffer buffer = new FieldUpdatesBuffer(counter, update, int.MaxValue);
        buffer.AddUpdate(new Term("id", "1"), intValue, int.MaxValue);
        buffer.AddUpdate(new Term("id", "2"), intValue, int.MaxValue);
        if (valueForThree)
        {
            buffer.AddUpdate(new Term("id", "3"), intValue, int.MaxValue);
        }
        else
        {
            buffer.AddNoValue(new Term("id", "3"), int.MaxValue);
        }

        buffer.AddUpdate(new Term("id", "4"), intValue, int.MaxValue);
        buffer.Finish();
        FieldUpdatesBuffer.BufferedUpdateIterator iterator = buffer.GetEnumerator();
        FieldUpdatesBuffer.BufferedUpdate value;
        int count = 0;
        while ((value = iterator.Next()) != null)
        {
            bool hasValue = count != 3 || valueForThree;
            AssertEquals("" + (count++), value.termValue.Utf8ToString());
            AssertEquals("id", value.termField);
            AssertEquals(hasValue, value.hasValue);
            if (hasValue)
            {
                AssertEquals(intValue, value.numericValue);
            }
            else
            {
                AssertEquals(0, value.numericValue);
            }

            AssertEquals(int.MaxValue, value.docUpTo);
        }

        AssertTrue(buffer.IsNumeric());
    }

    public virtual void TestUpdateShareValuesBinary()
    {
        Counter counter = Counter.NewCounter();
        bool valueForThree = Random().NextBoolean();
        DocValuesUpdate.BinaryDocValuesUpdate update = new DocValuesUpdate.BinaryDocValuesUpdate(new Term("id", "0"), "enabled", new BytesRef(""));
        FieldUpdatesBuffer buffer = new FieldUpdatesBuffer(counter, update, int.MaxValue);
        buffer.AddUpdate(new Term("id", "1"), new BytesRef(""), int.MaxValue);
        buffer.AddUpdate(new Term("id", "2"), new BytesRef(""), int.MaxValue);
        if (valueForThree)
        {
            buffer.AddUpdate(new Term("id", "3"), new BytesRef(""), int.MaxValue);
        }
        else
        {
            buffer.AddNoValue(new Term("id", "3"), int.MaxValue);
        }

        buffer.AddUpdate(new Term("id", "4"), new BytesRef(""), int.MaxValue);
        buffer.Finish();
        FieldUpdatesBuffer.BufferedUpdateIterator iterator = buffer.GetEnumerator();
        FieldUpdatesBuffer.BufferedUpdate value;
        int count = 0;
        while ((value = iterator.Next()) != null)
        {
            bool hasValue = count != 3 || valueForThree;
            AssertEquals("" + (count++), value.termValue.Utf8ToString());
            AssertEquals("id", value.termField);
            AssertEquals(hasValue, value.hasValue);
            if (hasValue)
            {
                AssertEquals(new BytesRef(""), value.binaryValue);
            }
            else
            {
                AssertNull(value.binaryValue);
            }

            AssertEquals(int.MaxValue, value.docUpTo);
        }

        AssertFalse(buffer.IsNumeric());
    }

    internal virtual DocValuesUpdate.BinaryDocValuesUpdate GetRandomBinaryUpdate(int docIdUpTo)
    {
        string termField = RandomPicks.RandomFrom(Random(), DummyArrays.AsList("id", "_id", "some_other_field"));
        string docId = "" + Random().NextInt(10);
        DocValuesUpdate.BinaryDocValuesUpdate value = new DocValuesUpdate.BinaryDocValuesUpdate(new Term(termField, docId), "binary", Rarely() ? null : new BytesRef(TestUtil.RandomRealisticUnicodeString(Random())));
        return Rarely() ? value.PrepareForApply(docIdUpTo) : value;
    }

    internal virtual DocValuesUpdate.NumericDocValuesUpdate GetRandomNumericUpdate(int docIdUpTo)
    {
        string termField = RandomPicks.RandomFrom(Random(), DummyArrays.AsList("id", "_id", "some_other_field"));
        string docId = "" + Random().NextInt(10);
        DocValuesUpdate.NumericDocValuesUpdate value = new DocValuesUpdate.NumericDocValuesUpdate(new Term(termField, docId), "numeric", Rarely() ? null : Long.ValueOf(Random().NextInt(100)));
        return Rarely() ? value.PrepareForApply(docIdUpTo) : value;
    }

    public virtual void TestBinaryRandom()
    {
        IList<DocValuesUpdate.BinaryDocValuesUpdate> updates = new List<DocValuesUpdate.BinaryDocValuesUpdate>();
        int numUpdates = 1 + Random().NextInt(1000);
        Counter counter = Counter.NewCounter();
        DocValuesUpdate.BinaryDocValuesUpdate randomUpdate = GetRandomBinaryUpdate(0);
        updates.Add(randomUpdate);
        FieldUpdatesBuffer buffer = new FieldUpdatesBuffer(counter, randomUpdate, randomUpdate.docIDUpTo);
        for (int i = 0; i < numUpdates; i++)
        {
            randomUpdate = GetRandomBinaryUpdate(i + 1);
            updates.Add(randomUpdate);
            if (randomUpdate.hasValue)
            {
                buffer.AddUpdate(randomUpdate.term, randomUpdate.GetValue(), randomUpdate.docIDUpTo);
            }
            else
            {
                buffer.AddNoValue(randomUpdate.term, randomUpdate.docIDUpTo);
            }
        }

        buffer.Finish();
        FieldUpdatesBuffer.BufferedUpdateIterator iterator = buffer.GetEnumerator();
        FieldUpdatesBuffer.BufferedUpdate value;
        int count = 0;
        while ((value = iterator.Next()) != null)
        {
            randomUpdate = updates[count++];
            AssertEquals(randomUpdate.term.bytes.Utf8ToString(), value.termValue.Utf8ToString());
            AssertEquals(randomUpdate.term.field, value.termField);
            AssertEquals("count: " + count, randomUpdate.hasValue, value.hasValue);
            if (randomUpdate.hasValue)
            {
                AssertEquals(randomUpdate.GetValue(), value.binaryValue);
            }
            else
            {
                AssertNull(value.binaryValue);
            }

            AssertEquals(randomUpdate.docIDUpTo, value.docUpTo);
        }

        AssertEquals(count, updates.Count);
    }

    public virtual void TestNumericRandom()
    {
        IList<DocValuesUpdate.NumericDocValuesUpdate> updates = new List<DocValuesUpdate.NumericDocValuesUpdate>();
        int numUpdates = 1 + Random().NextInt(1000);
        Counter counter = Counter.NewCounter();
        DocValuesUpdate.NumericDocValuesUpdate randomUpdate = GetRandomNumericUpdate(0);
        updates.Add(randomUpdate);
        FieldUpdatesBuffer buffer = new FieldUpdatesBuffer(counter, randomUpdate, randomUpdate.docIDUpTo);
        for (int i = 0; i < numUpdates; i++)
        {
            randomUpdate = GetRandomNumericUpdate(i + 1);
            updates.Add(randomUpdate);
            if (randomUpdate.hasValue)
            {
                buffer.AddUpdate(randomUpdate.term, randomUpdate.GetValue(), randomUpdate.docIDUpTo);
            }
            else
            {
                buffer.AddNoValue(randomUpdate.term, randomUpdate.docIDUpTo);
            }
        }

        buffer.Finish();
        DocValuesUpdate.NumericDocValuesUpdate lastUpdate = randomUpdate;
        bool termsSorted = lastUpdate.hasValue && updates.Stream().AllMatch(((update) => update.field.Equals(lastUpdate.field) && update.hasValue && update.GetValue() == lastUpdate.GetValue()));
        AssertBufferUpdates(buffer, updates, termsSorted);
    }

    public virtual void TestNoNumericValue()
    {
        DocValuesUpdate.NumericDocValuesUpdate update = new DocValuesUpdate.NumericDocValuesUpdate(new Term("id", "1"), "age", null);
        FieldUpdatesBuffer buffer = new FieldUpdatesBuffer(Counter.NewCounter(), update, update.docIDUpTo);
        AssertEquals(0, buffer.GetMinNumeric());
        AssertEquals(0, buffer.GetMaxNumeric());
    }

    public virtual void TestSortAndDedupNumericUpdatesByTerms()
    {
        IList<DocValuesUpdate.NumericDocValuesUpdate> updates = new List<DocValuesUpdate.NumericDocValuesUpdate>();
        int numUpdates = 1 + Random().NextInt(1000);
        Counter counter = Counter.NewCounter();
        string termField = RandomPicks.RandomFrom(Random(), DummyArrays.AsList("id", "_id", "some_other_field"));
        long docValue = 1 + Random().NextInt(1000);
        DocValuesUpdate.NumericDocValuesUpdate randomUpdate = new DocValuesUpdate.NumericDocValuesUpdate(new Term(termField, Convert.ToString(Random().NextInt(1000))), "numeric", docValue);
        randomUpdate = randomUpdate.PrepareForApply(0);
        updates.Add(randomUpdate);
        FieldUpdatesBuffer buffer = new FieldUpdatesBuffer(counter, randomUpdate, randomUpdate.docIDUpTo);
        for (int i = 0; i < numUpdates; i++)
        {
            randomUpdate = new DocValuesUpdate.NumericDocValuesUpdate(new Term(termField, Convert.ToString(Random().NextInt(1000))), "numeric", docValue);
            randomUpdate = randomUpdate.PrepareForApply(i + 1);
            updates.Add(randomUpdate);
            buffer.AddUpdate(randomUpdate.term, randomUpdate.GetValue(), randomUpdate.docIDUpTo);
        }

        buffer.Finish();
        AssertBufferUpdates(buffer, updates, true);
    }

    internal virtual void AssertBufferUpdates(FieldUpdatesBuffer buffer, IList<DocValuesUpdate.NumericDocValuesUpdate> updates, bool termSorted)
    {
        if (termSorted)
        {
            updates.Sort(Comparator.Comparing<DocValuesUpdate.NumericDocValuesUpdate>(((u) => u.term.bytes)));
            SortedDictionary<BytesRef, DocValuesUpdate.NumericDocValuesUpdate> byTerms = new TreeMap<BytesRef, DocValuesUpdate.NumericDocValuesUpdate>();
            foreach (DocValuesUpdate.NumericDocValuesUpdate update in updates)
            {
                byTerms.Compute(update.term.bytes, ((_, v) => v != null && v.docIDUpTo >= update.docIDUpTo ? v : update));
            }

            updates = new List<DocValuesUpdate.NumericDocValuesUpdate>(byTerms.Values());
        }

        FieldUpdatesBuffer.BufferedUpdateIterator iterator = buffer.GetEnumerator();
        FieldUpdatesBuffer.BufferedUpdate value;
        int count = 0;
        long min = long.MaxValue;
        long max = long.MinValue;
        bool hasAtLeastOneValue = false;
        DocValuesUpdate.NumericDocValuesUpdate expectedUpdate;
        while ((value = iterator.Next()) != null)
        {
            long v = buffer.GetNumericValue(count);
            expectedUpdate = updates[count++];
            AssertEquals(expectedUpdate.term.bytes.Utf8ToString(), value.termValue.Utf8ToString());
            AssertEquals(expectedUpdate.term.field, value.termField);
            AssertEquals(expectedUpdate.hasValue, value.hasValue);
            if (expectedUpdate.hasValue)
            {
                AssertEquals(expectedUpdate.GetValue(), value.numericValue);
                AssertEquals(v, value.numericValue);
                min = Math.Min(min, v);
                max = Math.Max(max, v);
                hasAtLeastOneValue = true;
            }
            else
            {
                AssertEquals(0, value.numericValue);
                AssertEquals(0, v);
            }

            AssertEquals(expectedUpdate.docIDUpTo, value.docUpTo);
        }

        if (hasAtLeastOneValue)
        {
            AssertEquals(max, buffer.GetMaxNumeric());
            AssertEquals(min, buffer.GetMinNumeric());
        }
        else
        {
            AssertEquals(0, buffer.GetMaxNumeric());
            AssertEquals(0, buffer.GetMinNumeric());
        }

        AssertEquals(count, updates.Count);
    }
}