using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Document.Column;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Packed;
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
internal class NumericDocValuesWriter : DocValuesWriter<NumericDocValues>
{
    private readonly PackedLongValues.Builder pending;
    private PackedLongValues finalValues;
    private readonly Counter iwBytesUsed;
    private long bytesUsed;
    private DocsWithFieldSet docsWithField;
    private readonly FieldInfo fieldInfo;
    private int lastDocID = -1;
    internal NumericDocValuesWriter(FieldInfo fieldInfo, Counter iwBytesUsed)
    {
        pending = PackedLongValues.DeltaPackedBuilder(PackedInts.COMPACT);
        docsWithField = new DocsWithFieldSet();
        bytesUsed = pending.RamBytesUsed() + docsWithField.RamBytesUsed();
        this.fieldInfo = fieldInfo;
        this.iwBytesUsed = iwBytesUsed;
        iwBytesUsed.AddAndGet(bytesUsed);
    }

    public virtual void AddValue(int docID, long value)
    {
        if (docID <= lastDocID)
        {
            throw new ArgumentException("DocValuesField \"" + fieldInfo.name + "\" appears more than once in this document (only one value is allowed per field)");
        }

        pending.Add(value);
        docsWithField.Add(docID);
        UpdateBytesUsed();
        lastDocID = docID;
    }

    internal virtual void AddRepeatValues(int firstDocID, long value, int count)
    {
        if (count == 0)
        {
            return;
        }

        if (Asserts.Enabled && !(firstDocID > lastDocID))
            throw new InvalidOperationException("firstDocID>lastDocID");
        pending.Add(value, count);
        docsWithField.AddRange(firstDocID, firstDocID + count);
        UpdateBytesUsed();
        lastDocID = firstDocID + count - 1;
    }

    internal virtual void AddDenseValues(int firstDocID, LongValuesCursor cursor)
    {
        int numValues = cursor.Size();
        if (numValues == 0)
        {
            return;
        }

        if (Asserts.Enabled && !(firstDocID > lastDocID))
            throw new InvalidOperationException("firstDocID>lastDocID");
        pending.Add(cursor);
        docsWithField.AddRange(firstDocID, firstDocID + numValues);
        UpdateBytesUsed();
        lastDocID = firstDocID + numValues - 1;
    }

    private void UpdateBytesUsed()
    {
        long newBytesUsed = pending.RamBytesUsed() + docsWithField.RamBytesUsed();
        iwBytesUsed.AddAndGet(newBytesUsed - bytesUsed);
        bytesUsed = newBytesUsed;
    }

    public virtual NumericDocValues GetDocValues()
    {
        if (finalValues == null)
        {
            finalValues = pending.Build();
        }

        return new BufferedNumericDocValues(finalValues, docsWithField.GetEnumerator());
    }

    internal static NumericDVs SortDocValues(int maxDoc, Lucene.Index.Sorter.DocMap sortMap, NumericDocValues oldDocValues, bool dense)
    {
        FixedBitSet docsWithField = null;
        if (dense == false)
        {
            docsWithField = new FixedBitSet(maxDoc);
        }

        long[] values = new long[maxDoc];
        while (true)
        {
            int docID = oldDocValues.NextDoc();
            if (docID == NO_MORE_DOCS)
            {
                break;
            }

            int newDocID = sortMap.OldToNew(docID);
            if (docsWithField != null)
            {
                docsWithField.Set(newDocID);
            }

            values[newDocID] = oldDocValues.LongValue();
        }

        return new NumericDVs(values, docsWithField);
    }

    public virtual void Flush(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap, DocValuesConsumer dvConsumer)
    {
        if (finalValues == null)
        {
            finalValues = pending.Build();
        }

        dvConsumer.AddNumericField(fieldInfo, GetDocValuesProducer(fieldInfo, finalValues, docsWithField, sortMap));
    }

    internal static DocValuesProducer GetDocValuesProducer(FieldInfo writerFieldInfo, PackedLongValues values, DocsWithFieldSet docsWithField, Lucene.Index.Sorter.DocMap sortMap)
    {
        NumericDVs sorted;
        if (sortMap != null)
        {
            NumericDocValues oldValues = new BufferedNumericDocValues(values, docsWithField.GetEnumerator());
            sorted = SortDocValues(sortMap.Size(), sortMap, oldValues, sortMap.Size() == docsWithField.Cardinality());
        }
        else
        {
            sorted = null;
        }

        return new AnonymousEmptyDocValuesProducer(writerFieldInfo, sorted, values, docsWithField);
    }

    private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
    {
        public override NumericDocValues GetNumeric(FieldInfo fieldInfo)
        {
            if (fieldInfo != writerFieldInfo)
            {
                throw new ArgumentException("wrong fieldInfo");
            }

            if (sorted == null)
            {
                return new BufferedNumericDocValues(values, this.docsWithField.GetEnumerator());
            }
            else
            {
                return new SortingNumericDocValues(sorted);
            }
        }

        private readonly FieldInfo writerFieldInfo;
        private readonly NumericDVs sorted;
        private readonly PackedLongValues values;
        private readonly DocsWithFieldSet docsWithField;

        public AnonymousEmptyDocValuesProducer(FieldInfo writerFieldInfo, NumericDVs sorted, PackedLongValues values, DocsWithFieldSet docsWithField)
        {
            this.writerFieldInfo = writerFieldInfo;
            this.sorted = sorted;
            this.values = values;
            this.docsWithField = docsWithField;
        }
    }

    // iterates over the values we have in ram
    internal class BufferedNumericDocValues : NumericDocValues
    {
        internal readonly PackedLongValues.Iterator iter;
        internal readonly DocIdSetIterator docsWithField;
        private long value;
        internal BufferedNumericDocValues(PackedLongValues values, DocIdSetIterator docsWithFields)
        {
            this.iter = values.GetEnumerator();
            this.docsWithField = docsWithFields;
        }

        public override int DocID()
        {
            return docsWithField.DocID();
        }

        public override int NextDoc()
        {
            int docID = docsWithField.NextDoc();
            if (docID != NO_MORE_DOCS)
            {
                value = iter.Next();
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            return docsWithField.Cost();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            docsWithField.IntoBitSet(upTo, bitSet, offset);
        }

        public override int DocIDRunEnd()
        {
            return docsWithField.DocIDRunEnd();
        }

        public override long LongValue()
        {
            return value;
        }
    }

    internal class SortingNumericDocValues : NumericDocValues
    {
        private readonly NumericDVs dvs;
        private int docID = -1;
        private long cost = -1;
        internal SortingNumericDocValues(NumericDVs dvs)
        {
            this.dvs = dvs;
        }

        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            if (docID + 1 == dvs.MaxDoc())
            {
                docID = NO_MORE_DOCS;
            }
            else
            {
                docID = dvs.Advance(docID + 1);
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException("use nextDoc() instead");
        }

        public override bool AdvanceExact(int target)
        {
            // needed in IndexSorter#{Long|Int|Double|Float}Sorter
            docID = target;
            return dvs.AdvanceExact(target);
        }

        public override long LongValue()
        {
            return dvs.values[docID];
        }

        public override long Cost()
        {
            if (cost == -1)
            {
                cost = dvs.Cost();
            }

            return cost;
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            upTo = Math.Min(upTo, dvs.maxDoc);
            if (upTo > docID)
            {
                if (dvs.docsWithField == null)
                {
                    bitSet.Set(docID - offset, upTo - offset);
                    docID = upTo;
                }
                else
                {
                    FixedBitSet.OrRange(dvs.docsWithField, docID, bitSet, docID - offset, upTo - docID);
                    // set the current doc
                    docID = upTo < dvs.maxDoc ? dvs.Advance(upTo) : NO_MORE_DOCS;
                }
            }
        }
    }

    internal class NumericDVs
    {
        internal readonly long[] values;
        internal readonly FixedBitSet docsWithField;
        internal readonly int maxDoc;
        internal NumericDVs(long[] values, FixedBitSet docsWithField)
        {
            this.values = values;
            this.docsWithField = docsWithField;
            this.maxDoc = values.Length;
        }

        internal virtual int MaxDoc()
        {
            return maxDoc;
        }

        internal bool AdvanceExact(int target)
        {
            if (docsWithField != null)
            {
                return docsWithField[target];
            }

            return true;
        }

        internal int Advance(int target)
        {
            if (docsWithField != null)
            {
                return docsWithField.NextSetBit(target);
            }

            // Only called when target is less than maxDoc
            return target;
        }

        internal long Cost()
        {
            if (docsWithField != null)
            {
                return docsWithField.Cardinality();
            }

            return maxDoc;
        }
    }
}
