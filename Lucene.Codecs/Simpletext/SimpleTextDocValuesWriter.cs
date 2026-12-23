using Lucene.Codecs;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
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
using Number = System.DummyNumber;
using System.Globalization;

namespace Lucene.Codecs.Simpletext;
internal class SimpleTextDocValuesWriter : DocValuesConsumer
{
    internal static readonly BytesRef END = new BytesRef("END");
    internal static readonly BytesRef FIELD = new BytesRef("field ");
    internal static readonly BytesRef TYPE = new BytesRef("  type ");
    internal static readonly BytesRef DOCCOUNT = new BytesRef("  doccount ");
    // used for numerics
    // for deltas
    internal static readonly BytesRef ORIGIN = new BytesRef("  origin ");
    internal static readonly BytesRef MINVALUE = new BytesRef("  minvalue ");
    internal static readonly BytesRef MAXVALUE = new BytesRef("  maxvalue ");
    internal static readonly BytesRef MAXVALUECOUNT = new BytesRef("  maxvaluecount ");
    internal static readonly BytesRef PATTERN = new BytesRef("  pattern ");
    // used for bytes
    internal static readonly BytesRef LENGTH = new BytesRef("length ");
    internal static readonly BytesRef MAXLENGTH = new BytesRef("  maxlength ");
    // used for sorted bytes
    internal static readonly BytesRef NUMVALUES = new BytesRef("  numvalues ");
    internal static readonly BytesRef ORDPATTERN = new BytesRef("  ordpattern ");
    // used for skip data
    internal static readonly BytesRef SKIP_DATA = new BytesRef("  skipdata");
    internal static readonly BytesRef SKIP_INTERVAL = new BytesRef("    interval");
    internal static readonly BytesRef SKIP_MIN_DOC_ID = new BytesRef("      minDocID ");
    internal static readonly BytesRef SKIP_MAX_DOC_ID = new BytesRef("      maxDocID ");
    internal static readonly BytesRef SKIP_MIN_VALUE = new BytesRef("      minValue ");
    internal static readonly BytesRef SKIP_MAX_VALUE = new BytesRef("      maxValue ");
    internal static readonly BytesRef SKIP_DOC_COUNT = new BytesRef("      docCount ");
    internal static readonly BytesRef SKIP_END = new BytesRef("  skipend");
    internal static readonly int SKIP_INTERVAL_SIZE = 8;
    internal Lucene.Store.IndexOutput data;
    internal readonly BytesRefBuilder scratch = new BytesRefBuilder();
    internal readonly int numDocs;
    // for asserting
    private readonly HashSet<string> fieldsSeen = new HashSet<string>();
    public SimpleTextDocValuesWriter(SegmentWriteState state, string ext)
    {
        // System.out.println("WRITE: " + IndexFileNames.segmentFileName(state.segmentInfo.name,
        // state.segmentSuffix, ext) + " " + state.segmentInfo.maxDoc() + " docs");
        data = state.directory.CreateOutput(IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, ext), state.context);
        numDocs = state.segmentInfo.MaxDoc();
    }

    // for asserting
    private bool FieldSeen(string field)
    {
        if (Asserts.Enabled && !(!fieldsSeen.Contains(field)))
            throw new InvalidOperationException("field \"" + field + "\" was added more than once during flush");
        fieldsSeen.Add(field);
        return true;
    }

    public override void AddNumericField(FieldInfo field, DocValuesProducer valuesProducer)
    {
        if (Asserts.Enabled && !(FieldSeen(field.name)))
            throw new InvalidOperationException("FieldSeen(field.name)");
        if (Asserts.Enabled && !(field.GetDocValuesType() == DocValuesType.NUMERIC || field.HasNorms()))
            throw new InvalidOperationException("field.GetDocValuesType()==DocValuesType.NUMERIC||field.HasNorms()");
        WriteFieldEntry(field, DocValuesType.NUMERIC);
        // first pass to find min/max and accumulate skip intervals
        long minValue = long.MaxValue;
        long maxValue = long.MinValue;
        NumericDocValues values = valuesProducer.GetNumeric(field);
        int numValues = 0;
        IList<SkipInterval> skipIntervals = new List<SkipInterval>();
        int intervalDocCount = 0;
        int intervalMinDocID = -1;
        int intervalMaxDocID = -1;
        long intervalMinValue = long.MaxValue;
        long intervalMaxValue = long.MinValue;
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            long v = values.LongValue();
            minValue = Math.Min(minValue, v);
            maxValue = Math.Max(maxValue, v);
            numValues++;
            if (intervalDocCount == 0)
            {
                intervalMinDocID = doc;
            }

            intervalMaxDocID = doc;
            intervalMinValue = Math.Min(intervalMinValue, v);
            intervalMaxValue = Math.Max(intervalMaxValue, v);
            intervalDocCount++;
            if (intervalDocCount == SKIP_INTERVAL_SIZE)
            {
                skipIntervals.Add(new SkipInterval(intervalMinDocID, intervalMaxDocID, intervalMinValue, intervalMaxValue, intervalDocCount));
                intervalDocCount = 0;
                intervalMinValue = long.MaxValue;
                intervalMaxValue = long.MinValue;
            }
        }

        if (intervalDocCount > 0)
        {
            skipIntervals.Add(new SkipInterval(intervalMinDocID, intervalMaxDocID, intervalMinValue, intervalMaxValue, intervalDocCount));
        }

        // write absolute min and max for skipper
        SimpleTextUtil.Write(data, MINVALUE);
        SimpleTextUtil.Write(data, Convert.ToString(minValue, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        SimpleTextUtil.Write(data, MAXVALUE);
        SimpleTextUtil.Write(data, Convert.ToString(maxValue, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        SimpleTextUtil.Write(data, DOCCOUNT);
        SimpleTextUtil.Write(data, Convert.ToString(numValues, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        SimpleTextUtil.Write(data, MAXVALUECOUNT);
        SimpleTextUtil.Write(data, Convert.ToString(numValues == 0 ? 0 : 1, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        if (numValues != numDocs)
        {
            minValue = Math.Min(minValue, 0);
            maxValue = Math.Max(maxValue, 0);
        }

        // write our minimum value to the .dat, all entries are deltas from that
        SimpleTextUtil.Write(data, ORIGIN);
        SimpleTextUtil.Write(data, Convert.ToString(minValue, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        // build up our fixed-width "simple text packed ints"
        // format
        BigInteger maxBig = new BigInteger(maxValue);
        BigInteger minBig = new BigInteger(minValue);
        BigInteger diffBig = maxBig- minBig;
        int maxBytesPerValue = diffBig.ToString(CultureInfo.InvariantCulture).Length;
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < maxBytesPerValue; i++)
        {
            sb.Append('0');
        }

        // write our pattern to the .dat
        SimpleTextUtil.Write(data, PATTERN);
        SimpleTextUtil.Write(data, sb.ToString(), scratch);
        SimpleTextUtil.WriteNewline(data);
        string patternString = sb.ToString();
        DecimalFormat encoder = new DecimalFormat(patternString, new DecimalFormatSymbols(Locale.ROOT));
        int numDocsWritten = 0;
        // second pass to write the values
        values = valuesProducer.GetNumeric(field);
        for (int i = 0; i < numDocs; ++i)
        {
            if (values.DocID() < i)
            {
                values.NextDoc();
                if (Asserts.Enabled && !(values.DocID() >= i))
                    throw new InvalidOperationException("values.DocID()>=i");
            }

            long value = values.DocID() != i ? 0 : values.LongValue();
            if (Asserts.Enabled && !(value >= minValue))
                throw new InvalidOperationException("value>=minValue");
            Number delta = new BigInteger(value) - new BigInteger(minValue);
            string s = encoder.Format(delta);
            if (Asserts.Enabled && !(s.Length == patternString.Length))
                throw new InvalidOperationException("s.Length()==patternString.Length()");
            SimpleTextUtil.Write(data, s, scratch);
            SimpleTextUtil.WriteNewline(data);
            if (values.DocID() != i)
            {
                SimpleTextUtil.Write(data, "F", scratch);
            }
            else
            {
                SimpleTextUtil.Write(data, "T", scratch);
            }

            SimpleTextUtil.WriteNewline(data);
            numDocsWritten++;
            if (Asserts.Enabled && !(numDocsWritten <= numDocs))
                throw new InvalidOperationException("numDocsWritten<=numDocs");
        }

        if (Asserts.Enabled && !(numDocs == numDocsWritten))
            throw new InvalidOperationException("numDocs=" + numDocs + " numDocsWritten=" + numDocsWritten);
        WriteSkipData(skipIntervals);
    }

    public override void AddBinaryField(FieldInfo field, DocValuesProducer valuesProducer)
    {
        if (Asserts.Enabled && !(FieldSeen(field.name)))
            throw new InvalidOperationException("FieldSeen(field.name)");
        if (Asserts.Enabled && !(field.GetDocValuesType() == DocValuesType.BINARY))
            throw new InvalidOperationException("field.GetDocValuesType()==DocValuesType.BINARY");
        WriteFieldEntry(field, DocValuesType.BINARY);
        DoAddBinaryField(field, valuesProducer);
    }

    private void DoAddBinaryField(FieldInfo field, DocValuesProducer valuesProducer)
    {
        DoAddBinaryField(field, valuesProducer, -1);
    }

    private void DoAddBinaryField(FieldInfo field, DocValuesProducer valuesProducer, int maxValueCount)
    {
        int maxLength = 0;
        BinaryDocValues values = valuesProducer.GetBinary(field);
        int docCount = 0;
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            ++docCount;
            maxLength = Math.Max(maxLength, values.BinaryValue().ToString().Length);
        }

        SimpleTextUtil.Write(data, DOCCOUNT);
        SimpleTextUtil.Write(data, Convert.ToString(docCount, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        SimpleTextUtil.Write(data, MAXVALUECOUNT);
        SimpleTextUtil.Write(data, Convert.ToString(maxValueCount == -1 ? (docCount == 0 ? 0 : 1) : maxValueCount, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        // write maxLength
        SimpleTextUtil.Write(data, MAXLENGTH);
        SimpleTextUtil.Write(data, Convert.ToString(maxLength, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        int maxBytesLength = Convert.ToString(maxLength, CultureInfo.InvariantCulture).Length;
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < maxBytesLength; i++)
        {
            sb.Append('0');
        }

        // write our pattern for encoding lengths
        SimpleTextUtil.Write(data, PATTERN);
        SimpleTextUtil.Write(data, sb.ToString(), scratch);
        SimpleTextUtil.WriteNewline(data);
        DecimalFormat encoder = new DecimalFormat(sb.ToString(), new DecimalFormatSymbols(Locale.ROOT));
        values = valuesProducer.GetBinary(field);
        int numDocsWritten = 0;
        for (int i = 0; i < numDocs; ++i)
        {
            if (values.DocID() < i)
            {
                values.NextDoc();
                if (Asserts.Enabled && !(values.DocID() >= i))
                    throw new InvalidOperationException("values.DocID()>=i");
            }

            string stringVal = values.DocID() == i ? values.BinaryValue().ToString() : null;
            // write length
            int length = stringVal == null ? 0 : stringVal.Length;
            SimpleTextUtil.Write(data, LENGTH);
            SimpleTextUtil.Write(data, encoder.Format(length), scratch);
            SimpleTextUtil.WriteNewline(data);
            // write bytes as hex array
            if (stringVal != null)
            {
                SimpleTextUtil.Write(data, stringVal, scratch);
            }

            // pad to fit
            for (int j = length; j < maxLength; j++)
            {
                data.WriteByte((byte)(' '));
            }

            SimpleTextUtil.WriteNewline(data);
            if (stringVal == null)
            {
                SimpleTextUtil.Write(data, "F", scratch);
            }
            else
            {
                SimpleTextUtil.Write(data, "T", scratch);
            }

            SimpleTextUtil.WriteNewline(data);
            numDocsWritten++;
        }

        if (Asserts.Enabled && !(numDocs == numDocsWritten))
            throw new InvalidOperationException("numDocs==numDocsWritten");
    }

    public override void AddSortedField(FieldInfo field, DocValuesProducer valuesProducer)
    {
        if (Asserts.Enabled && !(FieldSeen(field.name)))
            throw new InvalidOperationException("FieldSeen(field.name)");
        if (Asserts.Enabled && !(field.GetDocValuesType() == DocValuesType.SORTED))
            throw new InvalidOperationException("field.GetDocValuesType()==DocValuesType.SORTED");
        WriteFieldEntry(field, DocValuesType.SORTED);
        int docCount = 0;
        IList<SkipInterval> skipIntervals = new List<SkipInterval>();
        int intervalDocCount = 0;
        int intervalMinDocID = -1;
        int intervalMaxDocID = -1;
        long intervalMinValue = long.MaxValue;
        long intervalMaxValue = long.MinValue;
        SortedDocValues values = valuesProducer.GetSorted(field);
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            ++docCount;
            int ord = values.OrdValue();
            if (intervalDocCount == 0)
            {
                intervalMinDocID = doc;
            }

            intervalMaxDocID = doc;
            intervalMinValue = Math.Min(intervalMinValue, ord);
            intervalMaxValue = Math.Max(intervalMaxValue, ord);
            intervalDocCount++;
            if (intervalDocCount == SKIP_INTERVAL_SIZE)
            {
                skipIntervals.Add(new SkipInterval(intervalMinDocID, intervalMaxDocID, intervalMinValue, intervalMaxValue, intervalDocCount));
                intervalDocCount = 0;
                intervalMinValue = long.MaxValue;
                intervalMaxValue = long.MinValue;
            }
        }

        if (intervalDocCount > 0)
        {
            skipIntervals.Add(new SkipInterval(intervalMinDocID, intervalMaxDocID, intervalMinValue, intervalMaxValue, intervalDocCount));
        }

        SimpleTextUtil.Write(data, DOCCOUNT);
        SimpleTextUtil.Write(data, Convert.ToString(docCount, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        SimpleTextUtil.Write(data, MAXVALUECOUNT);
        SimpleTextUtil.Write(data, Convert.ToString(docCount == 0 ? 0 : 1, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        int valueCount = 0;
        int maxLength = -1;
        Lucene.Index.TermsEnum terms = valuesProducer.GetSorted(field).TermsEnum();
        for (BytesRef value = terms.Next(); value != null; value = terms.Next())
        {
            maxLength = Math.Max(maxLength, value.length);
            valueCount++;
        }

        // write numValues
        SimpleTextUtil.Write(data, NUMVALUES);
        SimpleTextUtil.Write(data, Convert.ToString(valueCount, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        // write maxLength
        SimpleTextUtil.Write(data, MAXLENGTH);
        SimpleTextUtil.Write(data, Convert.ToString(maxLength, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        int maxBytesLength = Convert.ToString(maxLength, CultureInfo.InvariantCulture).Length;
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < maxBytesLength; i++)
        {
            sb.Append('0');
        }

        // write our pattern for encoding lengths
        SimpleTextUtil.Write(data, PATTERN);
        SimpleTextUtil.Write(data, sb.ToString(), scratch);
        SimpleTextUtil.WriteNewline(data);
        DecimalFormat encoder = new DecimalFormat(sb.ToString(), new DecimalFormatSymbols(Locale.ROOT));
        int maxOrdBytes = Convert.ToString(valueCount + 1L, CultureInfo.InvariantCulture).Length;
        sb.SetLength(0);
        for (int i = 0; i < maxOrdBytes; i++)
        {
            sb.Append('0');
        }

        // write our pattern for ords
        SimpleTextUtil.Write(data, ORDPATTERN);
        SimpleTextUtil.Write(data, sb.ToString(), scratch);
        SimpleTextUtil.WriteNewline(data);
        DecimalFormat ordEncoder = new DecimalFormat(sb.ToString(), new DecimalFormatSymbols(Locale.ROOT));
        // for asserts:
        int valuesSeen = 0;
        terms = valuesProducer.GetSorted(field).TermsEnum();
        for (BytesRef value = terms.Next(); value != null; value = terms.Next())
        {
            // write length
            SimpleTextUtil.Write(data, LENGTH);
            SimpleTextUtil.Write(data, encoder.Format(value.length), scratch);
            SimpleTextUtil.WriteNewline(data);
            // write bytes -- don't use SimpleText.write
            // because it escapes:
            data.WriteBytes(value.bytes, value.offset, value.length);
            // pad to fit
            for (int i = value.length; i < maxLength; i++)
            {
                data.WriteByte((byte)(' '));
            }

            SimpleTextUtil.WriteNewline(data);
            valuesSeen++;
            if (Asserts.Enabled && !(valuesSeen <= valueCount))
                throw new InvalidOperationException("valuesSeen<=valueCount");
        }

        if (Asserts.Enabled && !(valuesSeen == valueCount))
            throw new InvalidOperationException("valuesSeen==valueCount");
        values = valuesProducer.GetSorted(field);
        for (int i = 0; i < numDocs; ++i)
        {
            if (values.DocID() < i)
            {
                values.NextDoc();
                if (Asserts.Enabled && !(values.DocID() >= i))
                    throw new InvalidOperationException("values.DocID()>=i");
            }

            int ord = -1;
            if (values.DocID() == i)
            {
                ord = values.OrdValue();
            }

            SimpleTextUtil.Write(data, ordEncoder.Format(ord + 1L), scratch);
            SimpleTextUtil.WriteNewline(data);
        }

        WriteSkipData(skipIntervals);
    }

    public override void AddSortedNumericField(FieldInfo field, DocValuesProducer valuesProducer)
    {
        if (Asserts.Enabled && !(FieldSeen(field.name)))
            throw new InvalidOperationException("FieldSeen(field.name)");
        if (Asserts.Enabled && !(field.GetDocValuesType() == DocValuesType.SORTED_NUMERIC))
            throw new InvalidOperationException("field.GetDocValuesType()==DocValuesType.SORTED_NUMERIC");
        WriteFieldEntry(field, DocValuesType.SORTED_NUMERIC);
        long minValue = long.MaxValue;
        long maxValue = long.MinValue;
        int maxValueCount = 0;
        IList<SkipInterval> skipIntervals = new List<SkipInterval>();
        int intervalDocCount = 0;
        int intervalMinDocID = -1;
        int intervalMaxDocID = -1;
        long intervalMinValue = long.MaxValue;
        long intervalMaxValue = long.MinValue;
        SortedNumericDocValues values = valuesProducer.GetSortedNumeric(field);
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            int valueCount = values.DocValueCount();
            maxValueCount = Math.Max(maxValueCount, valueCount);
            if (intervalDocCount == 0)
            {
                intervalMinDocID = doc;
            }

            intervalMaxDocID = doc;
            for (int i = 0; i < valueCount; ++i)
            {
                long v = values.NextValue();
                minValue = Math.Min(minValue, v);
                maxValue = Math.Max(maxValue, v);
                intervalMinValue = Math.Min(intervalMinValue, v);
                intervalMaxValue = Math.Max(intervalMaxValue, v);
            }

            intervalDocCount++;
            if (intervalDocCount == SKIP_INTERVAL_SIZE)
            {
                skipIntervals.Add(new SkipInterval(intervalMinDocID, intervalMaxDocID, intervalMinValue, intervalMaxValue, intervalDocCount));
                intervalDocCount = 0;
                intervalMinValue = long.MaxValue;
                intervalMaxValue = long.MinValue;
            }
        }

        if (intervalDocCount > 0)
        {
            skipIntervals.Add(new SkipInterval(intervalMinDocID, intervalMaxDocID, intervalMinValue, intervalMaxValue, intervalDocCount));
        }

        // write absolute min and max for skipper
        SimpleTextUtil.Write(data, MINVALUE);
        SimpleTextUtil.Write(data, Convert.ToString(minValue, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        SimpleTextUtil.Write(data, MAXVALUE);
        SimpleTextUtil.Write(data, Convert.ToString(maxValue, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        DoAddBinaryField(field, new AnonymousEmptyDocValuesProducer(valuesProducer), maxValueCount);
        WriteSkipData(skipIntervals);
    }

    private sealed class AnonymousBinaryDocValues : BinaryDocValues
    {
        public override int NextDoc()
        {
            int doc = values.NextDoc();
            SetCurrentDoc();
            return doc;
        }

        public override int DocID()
        {
            return values.DocID();
        }

        public override long Cost()
        {
            return values.Cost();
        }

        public override int Advance(int target)
        {
            int doc = values.Advance(target);
            SetCurrentDoc();
            return doc;
        }

        public override bool AdvanceExact(int target)
        {
            if (values.AdvanceExact(target))
            {
                SetCurrentDoc();
                return true;
            }

            return false;
        }

        internal readonly StringBuilder builder = new StringBuilder();
        internal BytesRef binaryValue;
        private void SetCurrentDoc()
        {
            if (DocID() == NO_MORE_DOCS)
            {
                return;
            }

            builder.SetLength(0);
            for (int i = 0, count = values.DocValueCount(); i < count; ++i)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }

                builder.Append(Convert.ToString(values.NextValue(), CultureInfo.InvariantCulture));
            }

            binaryValue = new BytesRef(builder.ToString());
        }

        public override BytesRef BinaryValue()
        {
            return binaryValue;
        }

        private readonly SortedNumericDocValues values;
        public AnonymousBinaryDocValues(SortedNumericDocValues values)
        {
            this.values = values;
        }
    }

    private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
    {
        private DocValuesProducer valuesProducer;

        public AnonymousEmptyDocValuesProducer(DocValuesProducer valuesProducer)
        {
            this.valuesProducer = valuesProducer;
        }

        public override BinaryDocValues GetBinary(FieldInfo field)
        {
            SortedNumericDocValues values = valuesProducer.GetSortedNumeric(field);
            return new AnonymousBinaryDocValues(values);
        }
    }

    public override void AddSortedSetField(FieldInfo field, DocValuesProducer valuesProducer)
    {
        if (Asserts.Enabled && !(FieldSeen(field.name)))
            throw new InvalidOperationException("FieldSeen(field.name)");
        if (Asserts.Enabled && !(field.GetDocValuesType() == DocValuesType.SORTED_SET))
            throw new InvalidOperationException("field.GetDocValuesType()==DocValuesType.SORTED_SET");
        WriteFieldEntry(field, DocValuesType.SORTED_SET);
        int docCount = 0;
        int maxValueCount = 0;
        IList<SkipInterval> skipIntervals = new List<SkipInterval>();
        int intervalDocCount = 0;
        int intervalMinDocID = -1;
        int intervalMaxDocID = -1;
        long intervalMinValue = long.MaxValue;
        long intervalMaxValue = long.MinValue;
        SortedSetDocValues values = valuesProducer.GetSortedSet(field);
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            ++docCount;
            int docValueCount = values.DocValueCount();
            maxValueCount = Math.Max(maxValueCount, docValueCount);
            if (intervalDocCount == 0)
            {
                intervalMinDocID = doc;
            }

            intervalMaxDocID = doc;
            for (int i = 0; i < docValueCount; i++)
            {
                long ord = values.NextOrd();
                intervalMinValue = Math.Min(intervalMinValue, ord);
                intervalMaxValue = Math.Max(intervalMaxValue, ord);
            }

            intervalDocCount++;
            if (intervalDocCount == SKIP_INTERVAL_SIZE)
            {
                skipIntervals.Add(new SkipInterval(intervalMinDocID, intervalMaxDocID, intervalMinValue, intervalMaxValue, intervalDocCount));
                intervalDocCount = 0;
                intervalMinValue = long.MaxValue;
                intervalMaxValue = long.MinValue;
            }
        }

        if (intervalDocCount > 0)
        {
            skipIntervals.Add(new SkipInterval(intervalMinDocID, intervalMaxDocID, intervalMinValue, intervalMaxValue, intervalDocCount));
        }

        SimpleTextUtil.Write(data, DOCCOUNT);
        SimpleTextUtil.Write(data, Convert.ToString(docCount, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        SimpleTextUtil.Write(data, MAXVALUECOUNT);
        SimpleTextUtil.Write(data, Convert.ToString(maxValueCount, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        long valueCount = 0;
        int maxLength = 0;
        Lucene.Index.TermsEnum terms = valuesProducer.GetSortedSet(field).TermsEnum();
        for (BytesRef value = terms.Next(); value != null; value = terms.Next())
        {
            maxLength = Math.Max(maxLength, value.length);
            valueCount++;
        }

        // write numValues
        SimpleTextUtil.Write(data, NUMVALUES);
        SimpleTextUtil.Write(data, Convert.ToString(valueCount, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        // write maxLength
        SimpleTextUtil.Write(data, MAXLENGTH);
        SimpleTextUtil.Write(data, Convert.ToString(maxLength, CultureInfo.InvariantCulture), scratch);
        SimpleTextUtil.WriteNewline(data);
        int maxBytesLength = Convert.ToString(maxLength, CultureInfo.InvariantCulture).Length;
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < maxBytesLength; i++)
        {
            sb.Append('0');
        }

        // write our pattern for encoding lengths
        SimpleTextUtil.Write(data, PATTERN);
        SimpleTextUtil.Write(data, sb.ToString(), scratch);
        SimpleTextUtil.WriteNewline(data);
        DecimalFormat encoder = new DecimalFormat(sb.ToString(), new DecimalFormatSymbols(Locale.ROOT));
        // compute ord pattern: this is funny, we encode all values for all docs to find the maximum
        // length
        int maxOrdListLength = 0;
        StringBuilder sb2 = new StringBuilder();
        values = valuesProducer.GetSortedSet(field);
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = values.NextDoc())
        {
            sb2.SetLength(0);
            for (int i = 0; i < values.DocValueCount(); i++)
            {
                if (sb2.Length > 0)
                {
                    sb2.Append(",");
                }

                sb2.Append(values.NextOrd());
            }

            maxOrdListLength = Math.Max(maxOrdListLength, sb2.Length);
        }

        sb2.SetLength(0);
        for (int i = 0; i < maxOrdListLength; i++)
        {
            sb2.Append('X');
        }

        // write our pattern for ord lists
        SimpleTextUtil.Write(data, ORDPATTERN);
        SimpleTextUtil.Write(data, sb2.ToString(), scratch);
        SimpleTextUtil.WriteNewline(data);
        // for asserts:
        long valuesSeen = 0;
        terms = valuesProducer.GetSortedSet(field).TermsEnum();
        for (BytesRef value = terms.Next(); value != null; value = terms.Next())
        {
            // write length
            SimpleTextUtil.Write(data, LENGTH);
            SimpleTextUtil.Write(data, encoder.Format(value.length), scratch);
            SimpleTextUtil.WriteNewline(data);
            // write bytes -- don't use SimpleText.write
            // because it escapes:
            data.WriteBytes(value.bytes, value.offset, value.length);
            // pad to fit
            for (int i = value.length; i < maxLength; i++)
            {
                data.WriteByte((byte)(' '));
            }

            SimpleTextUtil.WriteNewline(data);
            valuesSeen++;
            if (Asserts.Enabled && !(valuesSeen <= valueCount))
                throw new InvalidOperationException("valuesSeen<=valueCount");
        }

        if (Asserts.Enabled && !(valuesSeen == valueCount))
            throw new InvalidOperationException("valuesSeen==valueCount");
        values = valuesProducer.GetSortedSet(field);
        // write the ords for each doc comma-separated
        for (int i = 0; i < numDocs; ++i)
        {
            if (values.DocID() < i)
            {
                values.NextDoc();
                if (Asserts.Enabled && !(values.DocID() >= i))
                    throw new InvalidOperationException("values.DocID()>=i");
            }

            sb2.SetLength(0);
            if (values.DocID() == i)
            {
                for (int j = 0; j < values.DocValueCount(); j++)
                {
                    if (sb2.Length > 0)
                    {
                        sb2.Append(",");
                    }

                    sb2.Append(values.NextOrd());
                }
            }

            // now pad to fit: these are numbers so spaces work well. reader calls trim()
            int numPadding = maxOrdListLength - sb2.Length;
            for (int j = 0; j < numPadding; j++)
            {
                sb2.Append(' ');
            }

            SimpleTextUtil.Write(data, sb2.ToString(), scratch);
            SimpleTextUtil.WriteNewline(data);
        }

        WriteSkipData(skipIntervals);
    }

    internal record SkipInterval(int minDocID, int maxDocID, long minValue, long maxValue, int docCount)
    {
    }

    private void WriteSkipData(IList<SkipInterval> intervals)
    {
        SimpleTextUtil.Write(data, SKIP_DATA);
        SimpleTextUtil.WriteNewline(data);
        foreach (SkipInterval interval in intervals)
        {
            SimpleTextUtil.Write(data, SKIP_INTERVAL);
            SimpleTextUtil.WriteNewline(data);
            SimpleTextUtil.Write(data, SKIP_MIN_DOC_ID);
            SimpleTextUtil.Write(data, Convert.ToString(interval.minDocID, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(data);
            SimpleTextUtil.Write(data, SKIP_MAX_DOC_ID);
            SimpleTextUtil.Write(data, Convert.ToString(interval.maxDocID, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(data);
            SimpleTextUtil.Write(data, SKIP_MIN_VALUE);
            SimpleTextUtil.Write(data, Convert.ToString(interval.minValue, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(data);
            SimpleTextUtil.Write(data, SKIP_MAX_VALUE);
            SimpleTextUtil.Write(data, Convert.ToString(interval.maxValue, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(data);
            SimpleTextUtil.Write(data, SKIP_DOC_COUNT);
            SimpleTextUtil.Write(data, Convert.ToString(interval.docCount, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(data);
        }

        SimpleTextUtil.Write(data, SKIP_END);
        SimpleTextUtil.WriteNewline(data);
    }

    /// <summary>
    /// write the header for this field
    /// </summary>
    private void WriteFieldEntry(FieldInfo field, DocValuesType type)
    {
        SimpleTextUtil.Write(data, FIELD);
        SimpleTextUtil.Write(data, field.name, scratch);
        SimpleTextUtil.WriteNewline(data);
        SimpleTextUtil.Write(data, TYPE);
        SimpleTextUtil.Write(data, type.ToString(), scratch);
        SimpleTextUtil.WriteNewline(data);
    }

    public override void Dispose()
    {
        if (data != null)
        {
            try
            {
                using (Lucene.Store.IndexOutput _ = data)
                {
                    if (Asserts.Enabled && !(!fieldsSeen.IsEmpty()))
                        throw new InvalidOperationException("!fieldsSeen.IsEmpty()");
                    // TODO: sheisty to do this here?
                    SimpleTextUtil.Write(data, END);
                    SimpleTextUtil.WriteNewline(data);
                    SimpleTextUtil.WriteChecksum(data, scratch);
                }
            }
            finally
            {
                data = null;
            }
        }
    }
}