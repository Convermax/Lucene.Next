using Lucene.Codecs;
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
internal class NormValuesWriter
{
    private DocsWithFieldSet docsWithField;
    private PackedLongValues.Builder pending;
    private readonly Counter iwBytesUsed;
    private long bytesUsed;
    private readonly FieldInfo fieldInfo;
    private int lastDocID = -1;
    public NormValuesWriter(FieldInfo fieldInfo, Counter iwBytesUsed)
    {
        docsWithField = new DocsWithFieldSet();
        pending = PackedLongValues.DeltaPackedBuilder(PackedInts.COMPACT);
        bytesUsed = pending.RamBytesUsed() + docsWithField.RamBytesUsed();
        this.fieldInfo = fieldInfo;
        this.iwBytesUsed = iwBytesUsed;
        iwBytesUsed.AddAndGet(bytesUsed);
    }

    public virtual void AddValue(int docID, long value)
    {
        if (docID <= lastDocID)
        {
            throw new ArgumentException("Norm for \"" + fieldInfo.name + "\" appears more than once in this document (only one value is allowed per field)");
        }

        pending.Add(value);
        docsWithField.Add(docID);
        UpdateBytesUsed();
        lastDocID = docID;
    }

    private void UpdateBytesUsed()
    {
        long newBytesUsed = pending.RamBytesUsed() + docsWithField.RamBytesUsed();
        iwBytesUsed.AddAndGet(newBytesUsed - bytesUsed);
        bytesUsed = newBytesUsed;
    }

    public virtual void Finish(int maxDoc)
    {
    }

    public virtual void Flush(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap, NormsConsumer normsConsumer)
    {
        PackedLongValues values = pending.Build();
        NumericDocValuesWriter.NumericDVs sorted;
        if (sortMap != null)
        {
            sorted = NumericDocValuesWriter.SortDocValues(state.segmentInfo.MaxDoc(), sortMap, new BufferedNorms(values, docsWithField.GetEnumerator()), sortMap.Size() == docsWithField.Cardinality());
        }
        else
        {
            sorted = null;
        }

        normsConsumer.AddNormsField(fieldInfo, new AnonymousNormsProducer(sorted, fieldInfo, values, this));
    }

    private sealed class AnonymousNormsProducer : NormsProducer
    {
        public override NumericDocValues GetNorms(FieldInfo fieldInfo2)
        {
            if (this.fieldInfo != this.pclass.fieldInfo)
            {
                throw new ArgumentException("wrong fieldInfo");
            }

            if (sorted == null)
            {
                return new BufferedNorms(values, this.pclass.docsWithField.GetEnumerator());
            }
            else
            {
                return new NumericDocValuesWriter.SortingNumericDocValues(sorted);
            }
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override void Dispose()
        {
        }

        private NormValuesWriter pclass;
        private NumericDocValuesWriter.NumericDVs? sorted;
        private FieldInfo fieldInfo;
        private PackedLongValues values;

        public AnonymousNormsProducer(NumericDocValuesWriter.NumericDVs? sorted, FieldInfo fieldInfo, PackedLongValues values, NormValuesWriter pclass)
        {
            this.pclass = pclass;
            this.sorted = sorted;
            this.fieldInfo = fieldInfo;
            this.values = values;
        }
    }

    // TODO: norms should only visit docs that had a field indexed!!
    // iterates over the values we have in ram
    private class BufferedNorms : NumericDocValues
    {
        internal readonly PackedLongValues.Iterator iter;
        internal readonly DocIdSetIterator docsWithField;
        private long value;
        internal BufferedNorms(PackedLongValues values, DocIdSetIterator docsWithFields)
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

        public override long LongValue()
        {
            return value;
        }
    }
}
