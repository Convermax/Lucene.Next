using static Lucene.Codecs.Simpletext.SimpleTextDocValuesWriter;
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
using System.Globalization;

namespace Lucene.Codecs.Simpletext;
internal class SimpleTextDocValuesReader : DocValuesProducer
{
    internal class OneField
    {
        internal int docCount;
        internal long dataStartFilePointer;
        internal string pattern;
        internal string ordPattern;
        internal int maxLength;
        internal bool fixedLength;
        internal long origin;
        internal long minValue;
        internal long maxValue;
        internal int maxValueCount;
        internal long numValues;
        internal IList<SimpleTextDocValuesWriter.SkipInterval> skipIntervals = Collections.EmptyList<SimpleTextDocValuesWriter.SkipInterval>();
    }

    internal readonly int maxDoc;
    internal readonly IndexInput data;
    internal readonly BytesRefBuilder scratch = new BytesRefBuilder();
    internal readonly Dictionary<string, OneField> fields = new Dictionary<string, OneField>();
    public SimpleTextDocValuesReader(SegmentReadState state, string ext)
    {
        // System.out.println("dir=" + state.directory + " seg=" + state.segmentInfo.name + " file=" +
        // IndexFileNames.segmentFileName(state.segmentInfo.name, state.segmentSuffix, ext));
        data = state.directory.OpenInput(IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, ext), state.context);
        maxDoc = state.segmentInfo.MaxDoc();
        while (true)
        {
            ReadLine();
            // System.out.println("READ field=" + scratch.utf8ToString());
            if (scratch.Get().Equals(END))
            {
                break;
            }

            if (Asserts.Enabled && !(StartsWith(FIELD)))
                throw new InvalidOperationException(scratch.Get().Utf8ToString());
            string fieldName = StripPrefix(FIELD);
            OneField field = new OneField();
            fields.Put(fieldName, field);
            ReadLine();
            if (Asserts.Enabled && !(StartsWith(TYPE)))
                throw new InvalidOperationException(scratch.Get().Utf8ToString());
            DocValuesType dvType = Enum.Parse<DocValuesType>(StripPrefix(TYPE));
            if (Asserts.Enabled && !(dvType != DocValuesType.NONE))
                throw new InvalidOperationException("dvType!=DocValuesType.NONE");
            if (dvType == DocValuesType.NUMERIC || dvType == DocValuesType.SORTED_NUMERIC)
            {
                ReadLine();
                if (Asserts.Enabled && !(StartsWith(MINVALUE)))
                    throw new InvalidOperationException("got " + scratch.Get().Utf8ToString() + " field=" + fieldName + " ext=" + ext);
                field.minValue = long.Parse(StripPrefix(MINVALUE), CultureInfo.InvariantCulture);
                ReadLine();
                if (Asserts.Enabled && !(StartsWith(MAXVALUE)))
                    throw new InvalidOperationException("got " + scratch.Get().Utf8ToString() + " field=" + fieldName + " ext=" + ext);
                field.maxValue = long.Parse(StripPrefix(MAXVALUE), CultureInfo.InvariantCulture);
            }

            ReadLine();
            if (Asserts.Enabled && !(StartsWith(DOCCOUNT)))
                throw new InvalidOperationException("got " + scratch.Get().Utf8ToString() + " field=" + fieldName + " ext=" + ext);
            field.docCount = int.Parse(StripPrefix(DOCCOUNT), CultureInfo.InvariantCulture);
            ReadLine();
            if (StartsWith(MAXVALUECOUNT))
            {
                field.maxValueCount = int.Parse(StripPrefix(MAXVALUECOUNT), CultureInfo.InvariantCulture);
                ReadLine();
            }
            else if (field.docCount == 0)
            {
                field.maxValueCount = 0;
            }
            else if (dvType == DocValuesType.NUMERIC || dvType == DocValuesType.SORTED)
            {
                field.maxValueCount = 1;
            }
            else
            {
                field.maxValueCount = -1;
            }

            if (dvType == DocValuesType.NUMERIC)
            {
                if (Asserts.Enabled && !(StartsWith(ORIGIN)))
                    throw new InvalidOperationException("got " + scratch.Get().Utf8ToString() + " field=" + fieldName + " ext=" + ext);
                field.origin = long.Parse(StripPrefix(ORIGIN), CultureInfo.InvariantCulture);
                ReadLine();
                if (Asserts.Enabled && !(StartsWith(PATTERN)))
                    throw new InvalidOperationException("StartsWith(PATTERN)");
                field.pattern = StripPrefix(PATTERN);
                field.dataStartFilePointer = data.GetFilePointer();
                data.Seek(data.GetFilePointer() + (1 + field.pattern.Length + 2) * (long)(maxDoc));
                field.skipIntervals = ReadSkipData();
            }
            else if (dvType == DocValuesType.BINARY || dvType == DocValuesType.SORTED_NUMERIC)
            {
                if (Asserts.Enabled && !(StartsWith(MAXLENGTH)))
                    throw new InvalidOperationException("StartsWith(MAXLENGTH)");
                field.maxLength = int.Parse(StripPrefix(MAXLENGTH), CultureInfo.InvariantCulture);
                ReadLine();
                if (Asserts.Enabled && !(StartsWith(PATTERN)))
                    throw new InvalidOperationException("StartsWith(PATTERN)");
                field.pattern = StripPrefix(PATTERN);
                field.dataStartFilePointer = data.GetFilePointer();
                data.Seek(data.GetFilePointer() + (9 + field.pattern.Length + field.maxLength + 2) * (long)(maxDoc));
                if (dvType == DocValuesType.SORTED_NUMERIC)
                {
                    field.skipIntervals = ReadSkipData();
                }
            }
            else if (dvType == DocValuesType.SORTED || dvType == DocValuesType.SORTED_SET)
            {
                if (Asserts.Enabled && !(StartsWith(NUMVALUES)))
                    throw new InvalidOperationException("StartsWith(NUMVALUES)");
                field.numValues = long.Parse(StripPrefix(NUMVALUES), CultureInfo.InvariantCulture);
                ReadLine();
                if (Asserts.Enabled && !(StartsWith(MAXLENGTH)))
                    throw new InvalidOperationException("StartsWith(MAXLENGTH)");
                field.maxLength = int.Parse(StripPrefix(MAXLENGTH), CultureInfo.InvariantCulture);
                ReadLine();
                if (Asserts.Enabled && !(StartsWith(PATTERN)))
                    throw new InvalidOperationException("StartsWith(PATTERN)");
                field.pattern = StripPrefix(PATTERN);
                ReadLine();
                if (Asserts.Enabled && !(StartsWith(ORDPATTERN)))
                    throw new InvalidOperationException("StartsWith(ORDPATTERN)");
                field.ordPattern = StripPrefix(ORDPATTERN);
                field.dataStartFilePointer = data.GetFilePointer();
                data.Seek(data.GetFilePointer() + (9 + field.pattern.Length + field.maxLength) * field.numValues + (1 + field.ordPattern.Length) * (long)(maxDoc));
                field.skipIntervals = ReadSkipData();
            }
            else
            {
                throw new InvalidOperationException();
            }
        }

        // We should only be called from above if at least one
        // field has DVs:
        if (Asserts.Enabled && !(!fields.IsEmpty()))
            throw new InvalidOperationException("!fields.IsEmpty()");
    }

    private IList<SimpleTextDocValuesWriter.SkipInterval> ReadSkipData()
    {
        ReadLine();
        if (Asserts.Enabled && !(StartsWith(SKIP_DATA)))
            throw new InvalidOperationException("got " + scratch.Get().Utf8ToString());
        IList<SimpleTextDocValuesWriter.SkipInterval> intervals = new List<SimpleTextDocValuesWriter.SkipInterval>();
        while (true)
        {
            ReadLine();
            if (StartsWith(SKIP_END))
            {
                break;
            }

            if (Asserts.Enabled && !(StartsWith(SKIP_INTERVAL)))
                throw new InvalidOperationException("got " + scratch.Get().Utf8ToString());
            ReadLine();
            if (Asserts.Enabled && !(StartsWith(SKIP_MIN_DOC_ID)))
                throw new InvalidOperationException("StartsWith(SKIP_MIN_DOC_ID)");
            int minDocID = int.Parse(StripPrefix(SKIP_MIN_DOC_ID), CultureInfo.InvariantCulture);
            ReadLine();
            if (Asserts.Enabled && !(StartsWith(SKIP_MAX_DOC_ID)))
                throw new InvalidOperationException("StartsWith(SKIP_MAX_DOC_ID)");
            int maxDocID = int.Parse(StripPrefix(SKIP_MAX_DOC_ID), CultureInfo.InvariantCulture);
            ReadLine();
            if (Asserts.Enabled && !(StartsWith(SKIP_MIN_VALUE)))
                throw new InvalidOperationException("StartsWith(SKIP_MIN_VALUE)");
            long minValue = long.Parse(StripPrefix(SKIP_MIN_VALUE), CultureInfo.InvariantCulture);
            ReadLine();
            if (Asserts.Enabled && !(StartsWith(SKIP_MAX_VALUE)))
                throw new InvalidOperationException("StartsWith(SKIP_MAX_VALUE)");
            long maxValue = long.Parse(StripPrefix(SKIP_MAX_VALUE), CultureInfo.InvariantCulture);
            ReadLine();
            if (Asserts.Enabled && !(StartsWith(SKIP_DOC_COUNT)))
                throw new InvalidOperationException("StartsWith(SKIP_DOC_COUNT)");
            int docCount = int.Parse(StripPrefix(SKIP_DOC_COUNT), CultureInfo.InvariantCulture);
            intervals.Add(new SimpleTextDocValuesWriter.SkipInterval(minDocID, maxDocID, minValue, maxValue, docCount));
        }

        return intervals;
    }

    public override NumericDocValues GetNumeric(FieldInfo fieldInfo)
    {
        IntFunction<long> values = GetNumericNonIterator(fieldInfo);
        if (values == null)
        {
            return null;
        }
        else
        {
            DocValuesIterator docsWithField = GetNumericDocsWithField(fieldInfo);
            return new AnonymousNumericDocValues(docsWithField, values);
        }
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        public override int NextDoc()
        {
            return docsWithField.NextDoc();
        }

        public override int DocID()
        {
            return docsWithField.DocID();
        }

        public override long Cost()
        {
            return docsWithField.Cost();
        }

        public override int Advance(int target)
        {
            return docsWithField.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            return docsWithField.AdvanceExact(target);
        }

        public override long LongValue()
        {
            return values(docsWithField.DocID());
        }

        private readonly DocValuesIterator docsWithField;
        private readonly IntFunction<long> values;
        public AnonymousNumericDocValues(DocValuesIterator docsWithField, IntFunction<long> values)
        {
            this.docsWithField = docsWithField;
            this.values = values;
        }
    }

    internal virtual IntFunction<long> GetNumericNonIterator(FieldInfo fieldInfo)
    {
        OneField field = fields[fieldInfo.name];
        if (Asserts.Enabled && !(field != null))
            throw new InvalidOperationException("field!=null");
        // SegmentCoreReaders already verifies this field is
        // valid:
        if (Asserts.Enabled && !(field != null))
            throw new InvalidOperationException("field=" + fieldInfo.name + " fields=" + fields);
        IndexInput @in = data.Clone();
        BytesRefBuilder scratch = new BytesRefBuilder();
        DecimalFormat decoder = new DecimalFormat(field.pattern, new DecimalFormatSymbols(Locale.ROOT));
        decoder.SetParseBigDecimal(true);
        return new AnonymousIntFunction(this, @in, field, decoder, scratch).Apply;
    }

    private sealed class AnonymousIntFunction/* : IntFunction<long>*/
    {
        public long Apply(int docID)
        {
            try
            {
                // System.out.println(Thread.currentThread().getName() + ": get docID=" + docID + " in=" +
                // in);
                if (docID < 0 || docID >= this.pclass.maxDoc)
                {
                    throw new IndexOutOfRangeException("docID must be 0 .. " + (this.pclass.maxDoc - 1) + "; got " + docID);
                }

                @in.Seek(field.dataStartFilePointer + (1 + field.pattern.Length + 2) * (long)(docID));
                SimpleTextUtil.ReadLine(@in, scratch);
                // System.out.println("parsing delta: " + scratch.utf8ToString());
                BigDecimal bd;
                try
                {
                    bd = (BigDecimal)(decoder.Parse(scratch.Get().Utf8ToString()));
                }
                catch (ParseException pe)
                {
                    throw new Lucene.Index.CorruptIndexException("failed to parse BigDecimal value", @in, pe);
                }

                // read the line telling us if it's real or not
                SimpleTextUtil.ReadLine(@in, scratch);
                return (new BigInteger(field.origin) + bd.ToBigIntegerExact()).LongValue();
            }
            catch (System.IO.IOException ioe)
            {
                throw new Exception(nameof(IOException), ioe);
            }
        }

        private readonly SimpleTextDocValuesReader pclass;
        private readonly IndexInput @in;
        private readonly OneField field;
        private readonly DecimalFormat decoder;
        private readonly BytesRefBuilder scratch;
        public AnonymousIntFunction(SimpleTextDocValuesReader pclass, IndexInput @in, OneField field, DecimalFormat decoder, BytesRefBuilder scratch)
        {
            this.pclass = pclass;
            this.@in = @in;
            this.field = field;
            this.decoder = decoder;
            this.scratch = scratch;
        }
    }

    private abstract class DocValuesIterator : DocIdSetIterator
    {
        internal abstract bool AdvanceExact(int target);
    }

    private DocValuesIterator GetNumericDocsWithField(FieldInfo fieldInfo)
    {
        OneField field = fields[fieldInfo.name];
        IndexInput @in = data.Clone();
        BytesRefBuilder scratch = new BytesRefBuilder();
        return new AnonymousDocValuesIterator(this, @in, field, scratch);
    }

    private sealed class AnonymousDocValuesIterator : DocValuesIterator
    {
        internal int doc = -1;
        public override int NextDoc()
        {
            return Advance(DocID() + 1);
        }

        public override int DocID()
        {
            return doc;
        }

        public override long Cost()
        {
            return this.pclass.maxDoc;
        }

        public override int Advance(int target)
        {
            for (int i = target; i < this.pclass.maxDoc; ++i)
            {
                @in.Seek(field.dataStartFilePointer + (1 + field.pattern.Length + 2) * (long)(i));
                // data
                SimpleTextUtil.ReadLine(@in, scratch);
                // 'T' or 'F'
                SimpleTextUtil.ReadLine(@in, scratch);
                if (scratch.ByteAt(0) == (byte)('T'))
                {
                    return doc = i;
                }
            }

            return doc = NO_MORE_DOCS;
        }

        internal override bool AdvanceExact(int target)
        {
            this.doc = target;
            @in.Seek(field.dataStartFilePointer + (1 + field.pattern.Length + 2) * (long)(target));
            // data
            SimpleTextUtil.ReadLine(@in, scratch);
            // 'T' or 'F'
            SimpleTextUtil.ReadLine(@in, scratch);
            return scratch.ByteAt(0) == (byte)('T');
        }

        private readonly SimpleTextDocValuesReader pclass;
        private readonly IndexInput @in;
        private readonly OneField field;
        private readonly BytesRefBuilder scratch;
        public AnonymousDocValuesIterator(SimpleTextDocValuesReader pclass, IndexInput @in, OneField field, BytesRefBuilder scratch)
        {
            this.pclass = pclass;
            this.@in = @in;
            this.field = field;
            this.scratch = scratch;
        }
    }

    public override BinaryDocValues GetBinary(FieldInfo fieldInfo)
    {
        lock (this)
        {
            OneField field = fields[fieldInfo.name];
            // SegmentCoreReaders already verifies this field is
            // valid:
            if (Asserts.Enabled && !(field != null))
                throw new InvalidOperationException("field!=null");
            IndexInput @in = data.Clone();
            BytesRefBuilder scratch = new BytesRefBuilder();
            DecimalFormat decoder = new DecimalFormat(field.pattern, new DecimalFormatSymbols(Locale.ROOT));
            DocValuesIterator docsWithField = GetBinaryDocsWithField(fieldInfo);
            IntFunction<BytesRef> values = new AnonymousIntFunction1(this, @in, field, decoder, scratch).Apply;
            return new AnonymousBinaryDocValues(docsWithField, values);
        }
    }

    private sealed class AnonymousIntFunction1/* : IntFunction<BytesRef>*/
    {
        internal readonly BytesRefBuilder term = new BytesRefBuilder();
        internal readonly BytesRefBuilder termByteArray = new BytesRefBuilder();
        public BytesRef Apply(int docID)
        {
            try
            {
                if (docID < 0 || docID >= this.pclass.maxDoc)
                {
                    throw new IndexOutOfRangeException("docID must be 0 .. " + (this.pclass.maxDoc - 1) + "; got " + docID);
                }

                @in.Seek(field.dataStartFilePointer + (9 + field.pattern.Length + field.maxLength + 2) * (long)(docID));
                SimpleTextUtil.ReadLine(@in, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), LENGTH)))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),LENGTH)");
                int len;
                try
                {
                    len = decoder.Parse(Encoding.UTF8.GetString(scratch.Bytes(), LENGTH.length, scratch.Length() - LENGTH.length)).IntValue();
                }
                catch (ParseException pe)
                {
                    throw new Lucene.Index.CorruptIndexException("failed to parse int length", @in, pe);
                }

                termByteArray.GrowNoCopy(len);
                termByteArray.SetLength(len);
                @in.ReadBytes(termByteArray.Bytes(), 0, len);
                term.CopyBytes(SimpleTextUtil.FromBytesRefString(termByteArray.Get().Utf8ToString()));
                return term.Get();
            }
            catch (System.IO.IOException ioe)
            {
                throw new Exception(nameof(IOException), ioe);
            }
        }

        private readonly SimpleTextDocValuesReader pclass;
        private readonly IndexInput @in;
        private readonly OneField field;
        private readonly DecimalFormat decoder;
        private readonly BytesRefBuilder scratch;
        public AnonymousIntFunction1(SimpleTextDocValuesReader pclass, IndexInput @in, OneField field, DecimalFormat decoder, BytesRefBuilder scratch)
        {
            this.pclass = pclass;
            this.@in = @in;
            this.field = field;
            this.decoder = decoder;
            this.scratch = scratch;
        }
    }

    private sealed class AnonymousBinaryDocValues : BinaryDocValues
    {
        public override int NextDoc()
        {
            return docsWithField.NextDoc();
        }

        public override int DocID()
        {
            return docsWithField.DocID();
        }

        public override long Cost()
        {
            return docsWithField.Cost();
        }

        public override int Advance(int target)
        {
            return docsWithField.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            return docsWithField.AdvanceExact(target);
        }

        public override BytesRef BinaryValue()
        {
            return values(docsWithField.DocID());
        }

        private readonly DocValuesIterator docsWithField;
        private readonly IntFunction<BytesRef> values;
        public AnonymousBinaryDocValues(DocValuesIterator docsWithField, IntFunction<BytesRef> values)
        {
            this.docsWithField = docsWithField;
            this.values = values;
        }
    }

    private DocValuesIterator GetBinaryDocsWithField(FieldInfo fieldInfo)
    {
        OneField field = fields[fieldInfo.name];
        IndexInput @in = data.Clone();
        BytesRefBuilder scratch = new BytesRefBuilder();
        DecimalFormat decoder = new DecimalFormat(field.pattern, new DecimalFormatSymbols(Locale.ROOT));
        return new AnonymousDocValuesIterator1(this, @in, field, decoder, scratch);
    }

    private sealed class AnonymousDocValuesIterator1 : DocValuesIterator
    {
        internal int doc = -1;
        public override int NextDoc()
        {
            return Advance(DocID() + 1);
        }

        public override int DocID()
        {
            return doc;
        }

        public override long Cost()
        {
            return this.pclass.maxDoc;
        }

        public override int Advance(int target)
        {
            for (int i = target; i < this.pclass.maxDoc; ++i)
            {
                @in.Seek(field.dataStartFilePointer + (9 + field.pattern.Length + field.maxLength + 2) * (long)(i));
                SimpleTextUtil.ReadLine(@in, scratch);
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), LENGTH)))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),LENGTH)");
                int len;
                try
                {
                    len = decoder.Parse(Encoding.UTF8.GetString(scratch.Bytes(), LENGTH.length, scratch.Length() - LENGTH.length)).IntValue();
                }
                catch (ParseException pe)
                {
                    throw new Lucene.Index.CorruptIndexException("failed to parse int length", @in, pe);
                }

                // skip past bytes
                byte[] bytes = new byte[len];
                @in.ReadBytes(bytes, 0, len);
                // newline
                SimpleTextUtil.ReadLine(@in, scratch);
                // 'T' or 'F'
                SimpleTextUtil.ReadLine(@in, scratch);
                if (scratch.ByteAt(0) == (byte)('T'))
                {
                    return doc = i;
                }
            }

            return doc = NO_MORE_DOCS;
        }

        internal override bool AdvanceExact(int target)
        {
            this.doc = target;
            @in.Seek(field.dataStartFilePointer + (9 + field.pattern.Length + field.maxLength + 2) * (long)(target));
            SimpleTextUtil.ReadLine(@in, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), LENGTH)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),LENGTH)");
            int len;
            try
            {
                len = decoder.Parse(Encoding.UTF8.GetString(scratch.Bytes(), LENGTH.length, scratch.Length() - LENGTH.length)).IntValue();
            }
            catch (ParseException pe)
            {
                throw new Lucene.Index.CorruptIndexException("failed to parse int length", @in, pe);
            }

            // skip past bytes
            byte[] bytes = new byte[len];
            @in.ReadBytes(bytes, 0, len);
            // newline
            SimpleTextUtil.ReadLine(@in, scratch);
            // 'T' or 'F'
            SimpleTextUtil.ReadLine(@in, scratch);
            return scratch.ByteAt(0) == (byte)('T');
        }

        private readonly SimpleTextDocValuesReader pclass;
        private readonly IndexInput @in;
        private readonly OneField field;
        private readonly DecimalFormat decoder;
        private readonly BytesRefBuilder scratch;
        public AnonymousDocValuesIterator1(SimpleTextDocValuesReader pclass, IndexInput @in, OneField field, DecimalFormat decoder, BytesRefBuilder scratch)
        {
            this.pclass = pclass;
            this.@in = @in;
            this.field = field;
            this.decoder = decoder;
            this.scratch = scratch;
        }
    }

    public override SortedDocValues GetSorted(FieldInfo fieldInfo)
    {
        OneField field = fields[fieldInfo.name];
        // SegmentCoreReaders already verifies this field is
        // valid:
        if (Asserts.Enabled && !(field != null))
            throw new InvalidOperationException("field!=null");
        IndexInput @in = data.Clone();
        BytesRefBuilder scratch = new BytesRefBuilder();
        DecimalFormat decoder = new DecimalFormat(field.pattern, new DecimalFormatSymbols(Locale.ROOT));
        DecimalFormat ordDecoder = new DecimalFormat(field.ordPattern, new DecimalFormatSymbols(Locale.ROOT));
        return new AnonymousSortedDocValues(this, @in, field, ordDecoder, decoder, scratch);
    }

    private sealed class AnonymousSortedDocValues : SortedDocValues
    {
        internal int doc = -1;
        public override int NextDoc()
        {
            return Advance(DocID() + 1);
        }

        public override int DocID()
        {
            return doc;
        }

        public override long Cost()
        {
            return this.pclass.maxDoc;
        }

        internal int ord;
        public override int Advance(int target)
        {
            for (int i = target; i < this.pclass.maxDoc; ++i)
            {
                @in.Seek(field.dataStartFilePointer + field.numValues * (9 + field.pattern.Length + field.maxLength) + i * (long)((1 + field.ordPattern.Length)));
                SimpleTextUtil.ReadLine(@in, scratch);
                try
                {
                    ord = (int)(ordDecoder.Parse(scratch.Get().Utf8ToString()).LongValue()) - 1;
                }
                catch (ParseException pe)
                {
                    throw new Lucene.Index.CorruptIndexException("failed to parse ord", @in, pe);
                }

                if (ord >= 0)
                {
                    return doc = i;
                }
            }

            return doc = NO_MORE_DOCS;
        }

        public override bool AdvanceExact(int target)
        {
            this.doc = target;
            @in.Seek(field.dataStartFilePointer + field.numValues * (9 + field.pattern.Length + field.maxLength) + target * (long)((1 + field.ordPattern.Length)));
            SimpleTextUtil.ReadLine(@in, scratch);
            try
            {
                ord = (int)(ordDecoder.Parse(scratch.Get().Utf8ToString()).LongValue()) - 1;
            }
            catch (ParseException pe)
            {
                throw new Lucene.Index.CorruptIndexException("failed to parse ord", @in, pe);
            }

            return ord >= 0;
        }

        public override int OrdValue()
        {
            return ord;
        }

        internal readonly BytesRefBuilder term = new BytesRefBuilder();
        public override BytesRef LookupOrd(int ord)
        {
            if (ord < 0 || ord >= field.numValues)
            {
                throw new IndexOutOfRangeException("ord must be 0 .. " + (field.numValues - 1) + "; got " + ord);
            }

            @in.Seek(field.dataStartFilePointer + ord * (long)((9 + field.pattern.Length + field.maxLength)));
            SimpleTextUtil.ReadLine(@in, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), LENGTH)))
                throw new InvalidOperationException("got " + scratch.Get().Utf8ToString() + " in=" + @in);
            int len;
            try
            {
                len = decoder.Parse(Encoding.UTF8.GetString(scratch.Bytes(), LENGTH.length, scratch.Length() - LENGTH.length)).IntValue();
            }
            catch (ParseException pe)
            {
                throw new Lucene.Index.CorruptIndexException("failed to parse int length", @in, pe);
            }

            term.GrowNoCopy(len);
            term.SetLength(len);
            @in.ReadBytes(term.Bytes(), 0, len);
            return term.Get();
        }

        public override int GetValueCount()
        {
            return (int)(field.numValues);
        }

        private readonly SimpleTextDocValuesReader pclass;
        private readonly IndexInput @in;
        private readonly OneField field;
        private readonly DecimalFormat ordDecoder;
        private readonly DecimalFormat decoder;
        private readonly BytesRefBuilder scratch;
        public AnonymousSortedDocValues(SimpleTextDocValuesReader pclass, IndexInput @in, OneField field, DecimalFormat ordDecoder, DecimalFormat decoder, BytesRefBuilder scratch)
        {
            this.pclass = pclass;
            this.@in = @in;
            this.field = field;
            this.ordDecoder = ordDecoder;
            this.decoder = decoder;
            this.scratch = scratch;
        }
    }

    public override SortedNumericDocValues GetSortedNumeric(FieldInfo fieldInfo)
    {
        OneField field = fields.GetValueOrDefault(fieldInfo.name);
        if (Asserts.Enabled && !(field != null))
            throw new InvalidOperationException("field!=null");
        SortedNumericDocValues multi = GetMultiValuedSortedNumeric(fieldInfo);
        if (IsSingleValued(field) == false)
        {
            return multi;
        }

        // Every document has at most one value: expose the column as a singleton, like the default
        // codec does, so that consumers relying on DocValues.unwrapSingleton() see the same shape.
        return DocValues.Singleton(SortedNumericSelector.Wrap(multi, SortedNumericSelector.Type.MIN, SortField.Type.LONG));
    }

    /// <summary>
    /// Returns true if every document of the field has at most one value (according to the max value
    /// count recorded by the writer), in which case the field is exposed as a singleton.
    /// </summary>
    private static bool IsSingleValued(OneField field)
    {
        return field.maxValueCount >= 0 && field.maxValueCount <= 1;
    }

    private SortedNumericDocValues GetMultiValuedSortedNumeric(FieldInfo field)
    {
        BinaryDocValues binary = GetBinary(field);
        return new AnonymousSortedNumericDocValues(binary);
    }

    private sealed class AnonymousSortedNumericDocValues : SortedNumericDocValues
    {
        public override int NextDoc()
        {
            int doc = binary.NextDoc();
            SetCurrentDoc();
            return doc;
        }

        public override int DocID()
        {
            return binary.DocID();
        }

        public override long Cost()
        {
            return binary.Cost();
        }

        public override int Advance(int target)
        {
            int doc = binary.Advance(target);
            SetCurrentDoc();
            return doc;
        }

        public override bool AdvanceExact(int target)
        {
            if (binary.AdvanceExact(target))
            {
                SetCurrentDoc();
                return true;
            }

            return false;
        }

        internal long[] values;
        internal int index;
        private void SetCurrentDoc()
        {
            if (DocID() == NO_MORE_DOCS)
            {
                return;
            }

            string csv = binary.BinaryValue().Utf8ToString();
            if (csv.Length == 0)
            {
                values = new long[0];
            }
            else
            {
                string[] s = csv.Split(",");
                values = new long[s.Length];
                for (int i = 0; i < values.Length; i++)
                {
                    values[i] = long.Parse(s[i], CultureInfo.InvariantCulture);
                }
            }

            index = 0;
        }

        public override long NextValue()
        {
            return values[index++];
        }

        public override int DocValueCount()
        {
            return values.Length;
        }

        private readonly BinaryDocValues binary;
        public AnonymousSortedNumericDocValues(BinaryDocValues binary)
        {
            this.binary = binary;
        }
    }

    public override SortedSetDocValues GetSortedSet(FieldInfo fieldInfo)
    {
        OneField field = fields[fieldInfo.name];
        // SegmentCoreReaders already verifies this field is
        // valid:
        if (Asserts.Enabled && !(field != null))
            throw new InvalidOperationException("field!=null");
        SortedSetDocValues multi = GetMultiValuedSortedSet(field);
        if (IsSingleValued(field) == false)
        {
            return multi;
        }

        // Every document has at most one ordinal: expose the column as a singleton, like the default
        // codec does, so that consumers relying on DocValues.unwrapSingleton() see the same shape.
        return DocValues.Singleton(SortedSetSelector.Wrap(multi, SortedSetSelector.Type.MIN));
    }

    private SortedSetDocValues GetMultiValuedSortedSet(OneField field)
    {
        IndexInput @in = data.Clone();
        BytesRefBuilder scratch = new BytesRefBuilder();
        DecimalFormat decoder = new DecimalFormat(field.pattern, new DecimalFormatSymbols(Locale.ROOT));
        return new AnonymousSortedSetDocValues(this, @in, field, decoder, scratch);
    }

    private sealed class AnonymousSortedSetDocValues : SortedSetDocValues
    {
        internal string[] currentOrds = new string[0];
        internal int currentIndex = 0;
        internal readonly BytesRefBuilder term = new BytesRefBuilder();
        internal int doc = -1;
        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int DocID()
        {
            return doc;
        }

        public override long Cost()
        {
            return this.pclass.maxDoc;
        }

        public override int Advance(int target)
        {
            for (int i = target; i < this.pclass.maxDoc; ++i)
            {
                @in.Seek(field.dataStartFilePointer + field.numValues * (long)((9 + field.pattern.Length + field.maxLength)) + i * (long)((1 + field.ordPattern.Length)));
                SimpleTextUtil.ReadLine(@in, scratch);
                string ordList = scratch.Get().Utf8ToString().Trim();
                if (ordList.IsEmpty() == false)
                {
                    currentOrds = ordList.Split(",");
                    currentIndex = 0;
                    return doc = i;
                }
            }

            return doc = NO_MORE_DOCS;
        }

        public override bool AdvanceExact(int target)
        {
            @in.Seek(field.dataStartFilePointer + field.numValues * (long)((9 + field.pattern.Length + field.maxLength)) + target * (long)((1 + field.ordPattern.Length)));
            SimpleTextUtil.ReadLine(@in, scratch);
            string ordList = scratch.Get().Utf8ToString().Trim();
            doc = target;
            if (ordList.IsEmpty() == false)
            {
                currentOrds = ordList.Split(",");
                currentIndex = 0;
                return true;
            }

            return false;
        }

        public override long NextOrd()
        {
            return long.Parse(currentOrds[currentIndex++], CultureInfo.InvariantCulture);
        }

        public override int DocValueCount()
        {
            return currentOrds.Length;
        }

        public override BytesRef LookupOrd(long ord)
        {
            if (ord < 0 || ord >= field.numValues)
            {
                throw new IndexOutOfRangeException("ord must be 0 .. " + (field.numValues - 1) + "; got " + ord);
            }

            @in.Seek(field.dataStartFilePointer + ord * (9 + field.pattern.Length + field.maxLength));
            SimpleTextUtil.ReadLine(@in, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), LENGTH)))
                throw new InvalidOperationException("got " + scratch.Get().Utf8ToString() + " in=" + @in);
            int len;
            try
            {
                len = decoder.Parse(Encoding.UTF8.GetString(scratch.Bytes(), LENGTH.length, scratch.Length() - LENGTH.length)).IntValue();
            }
            catch (ParseException pe)
            {
                throw new Lucene.Index.CorruptIndexException("failed to parse int length", @in, pe);
            }

            term.GrowNoCopy(len);
            term.SetLength(len);
            @in.ReadBytes(term.Bytes(), 0, len);
            return term.Get();
        }

        public override long GetValueCount()
        {
            return field.numValues;
        }

        private readonly SimpleTextDocValuesReader pclass;
        private readonly IndexInput @in;
        private readonly OneField field;
        private readonly DecimalFormat decoder;
        private readonly BytesRefBuilder scratch;
        public AnonymousSortedSetDocValues(SimpleTextDocValuesReader pclass, IndexInput @in, OneField field, DecimalFormat decoder, BytesRefBuilder scratch)
        {
            this.pclass = pclass;
            this.@in = @in;
            this.field = field;
            this.decoder = decoder;
            this.scratch = scratch;
        }
    }

    public override void Dispose()
    {
        data.Dispose();
    }

    /// <summary>
    /// Used only in ctor:
    /// </summary>
    private void ReadLine()
    {
        SimpleTextUtil.ReadLine(data, scratch); // System.out.println("line: " + scratch.utf8ToString());
    }

    /// <summary>
    /// Used only in ctor:
    /// </summary>
    private bool StartsWith(BytesRef prefix)
    {
        return StringHelper.StartsWith(scratch.Get(), prefix);
    }

    /// <summary>
    /// Used only in ctor:
    /// </summary>
    private string StripPrefix(BytesRef prefix)
    {
        return Encoding.UTF8.GetString(scratch.Bytes(), prefix.length, scratch.Length() - prefix.length);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(fields=" + fields.Count + ")";
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        BytesRefBuilder scratch = new BytesRefBuilder();
        IndexInput clone = data.Clone();
        clone.Seek(0);
        // checksum is fixed-width encoded with 20 bytes, plus 1 byte for newline (the space is included
        // in SimpleTextUtil.CHECKSUM):
        long footerStartPos = clone.Length() - (SimpleTextUtil.CHECKSUM.length + 21);
        Lucene.Store.ChecksumIndexInput input = new BufferedChecksumIndexInput(clone);
        while (true)
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (input.GetFilePointer() >= footerStartPos)
            {
                // Make sure we landed at precisely the right location:
                if (input.GetFilePointer() != footerStartPos)
                {
                    throw new Lucene.Index.CorruptIndexException("SimpleText failure: footer does not start at expected position current=" + input.GetFilePointer() + " vs expected=" + footerStartPos, input);
                }

                SimpleTextUtil.CheckFooter(input);
                break;
            }
        }
    }

    public override DocValuesSkipper GetSkipper(FieldInfo fieldInfo)
    {
        bool numeric = fieldInfo.GetDocValuesType() == DocValuesType.NUMERIC || fieldInfo.GetDocValuesType() == DocValuesType.SORTED_NUMERIC;
        OneField field = fields[fieldInfo.name];
        // SegmentCoreReaders already verifies this field is
        // valid:
        if (Asserts.Enabled && !(field != null))
            throw new InvalidOperationException("field!=null");
        IList<SimpleTextDocValuesWriter.SkipInterval> intervals = field.skipIntervals;
        return new AnonymousDocValuesSkipper(intervals, numeric, field);
    }

    private sealed class AnonymousDocValuesSkipper : DocValuesSkipper
    {
        internal int cursor = -1;
        public override int NumLevels()
        {
            return 1;
        }

        public override long MinValue(int level)
        {
            if (cursor < 0 || cursor >= intervals.Count)
            {
                return MinValue();
            }

            return intervals[cursor].minValue;
        }

        public override long MaxValue(int level)
        {
            if (cursor < 0 || cursor >= intervals.Count)
            {
                return MaxValue();
            }

            return intervals[cursor].maxValue;
        }

        public override int DocCount(int level)
        {
            if (cursor < 0 || cursor >= intervals.Count)
            {
                return DocCount();
            }

            return intervals[cursor].docCount;
        }

        public override long MinValue()
        {
            return numeric ? field.minValue : 0;
        }

        public override long MaxValue()
        {
            return numeric ? field.maxValue : field.numValues - 1;
        }

        public override int DocCount()
        {
            return field.docCount;
        }

        public override int MaxValueCount()
        {
            return field.maxValueCount;
        }

        public override int MinDocID(int level)
        {
            if (cursor == -1)
            {
                return -1;
            }
            else if (cursor >= intervals.Count)
            {
                return DocIdSetIterator.NO_MORE_DOCS;
            }

            return intervals[cursor].minDocID;
        }

        public override int MaxDocID(int level)
        {
            if (cursor == -1)
            {
                return -1;
            }
            else if (cursor >= intervals.Count)
            {
                return DocIdSetIterator.NO_MORE_DOCS;
            }

            return intervals[cursor].maxDocID;
        }

        public override void Advance(int target)
        {
            if (intervals.IsEmpty())
            {
                cursor = 0;
                return;
            }

            if (cursor == -1)
            {
                cursor = 0;
            }

            while (cursor < intervals.Count && intervals[cursor].maxDocID < target)
            {
                cursor++;
            }
        }

        private readonly IList<SimpleTextDocValuesWriter.SkipInterval> intervals;
        private readonly bool numeric;
        private readonly OneField field;
        public AnonymousDocValuesSkipper(IList<SimpleTextDocValuesWriter.SkipInterval> intervals, bool numeric, OneField field)
        {
            this.intervals = intervals;
            this.numeric = numeric;
            this.field = field;
        }
    }
}