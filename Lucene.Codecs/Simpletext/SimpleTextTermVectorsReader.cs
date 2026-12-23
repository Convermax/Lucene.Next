using static Lucene.Codecs.Simpletext.SimpleTextTermVectorsWriter;
using Lucene.Codecs;
using Lucene.Index;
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

namespace Lucene.Codecs.Simpletext;
public class SimpleTextTermVectorsReader : TermVectorsReader
{
    private long[] offsets;
    /* docid -> offset in .vec file */
    private IndexInput @in;
    private BytesRefBuilder scratch = new BytesRefBuilder();
    private CharsRefBuilder scratchUTF16 = new CharsRefBuilder();
    public SimpleTextTermVectorsReader(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo si, Lucene.Store.IOContext context)
    {
        try
        {
            @in = directory.OpenInput(IndexFileNames.SegmentFileName(si.name, "", VECTORS_EXTENSION), context);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }

        ReadIndex(si.MaxDoc());
    }

    // used by clone
    internal SimpleTextTermVectorsReader(long[] offsets, IndexInput @in)
    {
        this.offsets = offsets;
        this.@in = @in;
    }

    // we don't actually write a .tvx-like index, instead we read the
    // vectors file in entirety up-front and save the offsets
    // so we can seek to the data later.
    private void ReadIndex(int maxDoc)
    {
        Lucene.Store.ChecksumIndexInput input = new BufferedChecksumIndexInput(@in);
        offsets = new long[maxDoc];
        int upto = 0;
        while (!scratch.Get().Equals(END))
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (StringHelper.StartsWith(scratch.Get(), DOC))
            {
                offsets[upto] = input.GetFilePointer();
                upto++;
            }
        }

        SimpleTextUtil.CheckFooter(input);
        if (Asserts.Enabled && !(upto == offsets.Length))
            throw new InvalidOperationException("upto==offsets.length");
    }

    public override Fields Get(int doc)
    {
        SortedDictionary<string, SimpleTVTerms> fields = new TreeMap<string, SimpleTVTerms>();
        @in.Seek(offsets[doc]);
        ReadLine();
        if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), NUMFIELDS)))
            throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),NUMFIELDS)");
        int numFields = ParseIntAt(NUMFIELDS.length);
        if (numFields == 0)
        {
            // no vectors for this doc
            return null;
        }

        for (int i = 0; i < numFields; i++)
        {
            ReadLine();
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), FIELD)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),FIELD)");
            // skip fieldNumber:
            ParseIntAt(FIELD.length);
            ReadLine();
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), FIELDNAME)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),FIELDNAME)");
            string fieldName = ReadString(FIELDNAME.length, scratch);
            ReadLine();
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), FIELDPOSITIONS)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),FIELDPOSITIONS)");
            bool positions = bool.Parse(ReadString(FIELDPOSITIONS.length, scratch));
            ReadLine();
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), FIELDOFFSETS)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),FIELDOFFSETS)");
            bool offsets = bool.Parse(ReadString(FIELDOFFSETS.length, scratch));
            ReadLine();
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), FIELDPAYLOADS)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),FIELDPAYLOADS)");
            bool payloads = bool.Parse(ReadString(FIELDPAYLOADS.length, scratch));
            ReadLine();
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), FIELDTERMCOUNT)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),FIELDTERMCOUNT)");
            int termCount = ParseIntAt(FIELDTERMCOUNT.length);
            SimpleTVTerms terms = new SimpleTVTerms(offsets, positions, payloads);
            fields.Put(fieldName, terms);
            BytesRefBuilder term = new BytesRefBuilder();
            for (int j = 0; j < termCount; j++)
            {
                ReadLine();
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), TERMTEXT)))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),TERMTEXT)");
                int termLength = scratch.Length() - TERMTEXT.length;
                term.GrowNoCopy(termLength);
                term.SetLength(termLength);
                Array.Copy(scratch.Bytes(), TERMTEXT.length, term.Bytes(), 0, termLength);
                SimpleTVPostings postings = new SimpleTVPostings();
                terms.terms.Put(term.ToBytesRef(), postings);
                ReadLine();
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), TERMFREQ)))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),TERMFREQ)");
                postings.freq = ParseIntAt(TERMFREQ.length);
                if (positions || offsets)
                {
                    if (positions)
                    {
                        postings.positions = new int[postings.freq];
                        if (payloads)
                        {
                            postings.payloads = new BytesRef[postings.freq];
                        }
                    }

                    if (offsets)
                    {
                        postings.startOffsets = new int[postings.freq];
                        postings.endOffsets = new int[postings.freq];
                    }

                    for (int k = 0; k < postings.freq; k++)
                    {
                        if (positions)
                        {
                            ReadLine();
                            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), POSITION)))
                                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),POSITION)");
                            postings.positions[k] = ParseIntAt(POSITION.length);
                            if (payloads)
                            {
                                ReadLine();
                                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), PAYLOAD)))
                                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),PAYLOAD)");
                                if (scratch.Length() - PAYLOAD.length == 0)
                                {
                                    postings.payloads[k] = null;
                                }
                                else
                                {
                                    byte[] payloadBytes = new byte[scratch.Length() - PAYLOAD.length];
                                    Array.Copy(scratch.Bytes(), PAYLOAD.length, payloadBytes, 0, payloadBytes.Length);
                                    postings.payloads[k] = new BytesRef(payloadBytes);
                                }
                            }
                        }

                        if (offsets)
                        {
                            ReadLine();
                            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), STARTOFFSET)))
                                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),STARTOFFSET)");
                            postings.startOffsets[k] = ParseIntAt(STARTOFFSET.length);
                            ReadLine();
                            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), ENDOFFSET)))
                                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),ENDOFFSET)");
                            postings.endOffsets[k] = ParseIntAt(ENDOFFSET.length);
                        }
                    }
                }
            }
        }

        return new SimpleTVFields(fields);
    }

    public override TermVectorsReader Clone()
    {
        if (@in == null)
        {
            throw new ObjectDisposedException("this TermVectorsReader is closed");
        }

        return new SimpleTextTermVectorsReader(offsets, @in.Clone());
    }

    public override void Dispose()
    {
        try
        {
            IOUtils.Dispose(@in);
        }
        finally
        {
            @in = null;
            offsets = null;
        }
    }

    private void ReadLine()
    {
        SimpleTextUtil.ReadLine(@in, scratch);
    }

    private int ParseIntAt(int offset)
    {
        scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), offset, scratch.Length() - offset);
        return ArrayUtil.ParseInt(scratchUTF16.Chars(), 0, scratchUTF16.Length());
    }

    private string ReadString(int offset, BytesRefBuilder scratch)
    {
        scratchUTF16.CopyUTF8Bytes(scratch.Bytes(), offset, scratch.Length() - offset);
        return scratchUTF16.ToString();
    }

    private class SimpleTVFields : Fields
    {
        private readonly SortedDictionary<string, SimpleTVTerms> fields;
        internal SimpleTVFields(SortedDictionary<string, SimpleTVTerms> fields)
        {
            this.fields = fields;
        }

        public override IEnumerator<string> GetEnumerator()
        {
            return Collections.UnmodifiableSet(fields.KeySet()).GetEnumerator();
        }

        public override Terms Terms(string field)
        {
            return fields[field];
        }

        public override int Size()
        {
            return fields.Count;
        }
    }

    private class SimpleTVTerms : Terms
    {
        internal readonly SortedDictionary<BytesRef, SimpleTVPostings> terms;
        internal readonly bool hasOffsets;
        internal readonly bool hasPositions;
        internal readonly bool hasPayloads;
        internal SimpleTVTerms(bool hasOffsets, bool hasPositions, bool hasPayloads)
        {
            this.hasOffsets = hasOffsets;
            this.hasPositions = hasPositions;
            this.hasPayloads = hasPayloads;
            terms = new TreeMap<BytesRef, SimpleTVPostings>();
        }

        public override Lucene.Index.TermsEnum GetEnumerator()
        {
            // TODO: reuse
            return new SimpleTVTermsEnum(terms);
        }

        public override long Size()
        {
            return terms.Count;
        }

        public override long GetSumTotalTermFreq()
        {
            // TODO: make it constant-time by pre-computing during indexing
            long ttf = 0;
            Lucene.Index.TermsEnum iterator = GetEnumerator();
            for (BytesRef b = iterator.Next(); b != null; b = iterator.Next())
            {
                ttf += iterator.TotalTermFreq();
            }

            return ttf;
        }

        public override long GetSumDocFreq()
        {
            return terms.Count;
        }

        public override int GetDocCount()
        {
            return 1;
        }

        public override bool HasFreqs()
        {
            return true;
        }

        public override bool HasOffsets()
        {
            return hasOffsets;
        }

        public override bool HasPositions()
        {
            return hasPositions;
        }

        public override bool HasPayloads()
        {
            return hasPayloads;
        }
    }

    private class SimpleTVPostings
    {
        internal int freq;
        internal int[] positions;
        internal int[] startOffsets;
        internal int[] endOffsets;
        internal BytesRef[] payloads;
    }

    private class SimpleTVTermsEnum : BaseTermsEnum
    {
        internal SortedDictionary<BytesRef, SimpleTVPostings> terms;
        internal IPeekableEnumerator<KeyValuePair<BytesRef, SimpleTextTermVectorsReader.SimpleTVPostings>> iterator;
        internal KeyValuePair<BytesRef, SimpleTextTermVectorsReader.SimpleTVPostings> current;
        internal SimpleTVTermsEnum(SortedDictionary<BytesRef, SimpleTVPostings> terms)
        {
            this.terms = terms;
            this.iterator = terms.EntrySet().GetEnumerator().AsPeekable();
        }

        public override Lucene.Index.TermsEnum.SeekStatus SeekCeil(BytesRef text)
        {
            iterator = terms.TailMap(text).EntrySet().GetEnumerator().AsPeekable();
            if (!iterator.HasNext())
            {
                return SeekStatus.END;
            }
            else
            {
                return Next().Equals(text) ? SeekStatus.FOUND : SeekStatus.NOT_FOUND;
            }
        }

        public override void SeekExact(long ord)
        {
            throw new NotSupportedException();
        }

        public override BytesRef Next()
        {
            if (!iterator.HasNext())
            {
                return null;
            }
            else
            {
                current = iterator.Next();
                return current.GetKey();
            }
        }

        public override BytesRef Term()
        {
            return current.GetKey();
        }

        public override long Ord()
        {
            throw new NotSupportedException();
        }

        public override int DocFreq()
        {
            return 1;
        }

        public override long TotalTermFreq()
        {
            return current.GetValue().freq;
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            if (PostingsEnum.FeatureRequested(flags, PostingsEnum.POSITIONS))
            {
                SimpleTVPostings postings = current.GetValue();
                if (postings.positions != null || postings.startOffsets != null)
                {
                    // TODO: reuse
                    SimpleTVPostingsEnum en = new SimpleTVPostingsEnum();
                    en.Reset(postings.positions, postings.startOffsets, postings.endOffsets, postings.payloads);
                    return en;
                }
            }

            // TODO: reuse
            SimpleTVDocsEnum e = new SimpleTVDocsEnum();
            e.Reset(PostingsEnum.FeatureRequested(flags, PostingsEnum.FREQS) == false ? 1 : current.GetValue().freq);
            return e;
        }

        public override ImpactsEnum Impacts(int flags)
        {
            return new SlowImpactsEnum(Postings(null, PostingsEnum.FREQS));
        }
    }

    // note: these two enum classes are exactly like the Default impl...
    private class SimpleTVDocsEnum : PostingsEnum
    {
        private bool didNext;
        private int doc = -1;
        private int freq;
        public override int Freq()
        {
            if (Asserts.Enabled && !(freq != -1))
                throw new InvalidOperationException("freq!=-1");
            return freq;
        }

        public override int NextPosition()
        {
            return -1;
        }

        public override int StartOffset()
        {
            return -1;
        }

        public override int EndOffset()
        {
            return -1;
        }

        public override BytesRef GetPayload()
        {
            return null;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            if (!didNext)
            {
                didNext = true;
                return (doc = 0);
            }
            else
            {
                return (doc = NO_MORE_DOCS);
            }
        }

        public override int Advance(int target)
        {
            return SlowAdvance(target);
        }

        public virtual void Reset(int freq)
        {
            this.freq = freq;
            this.doc = -1;
            didNext = false;
        }

        public override long Cost()
        {
            return 1;
        }
    }

    private class SimpleTVPostingsEnum : PostingsEnum
    {
        private bool didNext;
        private int doc = -1;
        private int nextPos;
        private int[] positions;
        private BytesRef[] payloads;
        private int[] startOffsets;
        private int[] endOffsets;
        public override int Freq()
        {
            if (positions != null)
            {
                return positions.Length;
            }
            else
            {
                if (Asserts.Enabled && !(startOffsets != null))
                    throw new InvalidOperationException("startOffsets!=null");
                return startOffsets.Length;
            }
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            if (!didNext)
            {
                didNext = true;
                return (doc = 0);
            }
            else
            {
                return (doc = NO_MORE_DOCS);
            }
        }

        public override int Advance(int target)
        {
            return SlowAdvance(target);
        }

        public virtual void Reset(int[] positions, int[] startOffsets, int[] endOffsets, BytesRef[] payloads)
        {
            this.positions = positions;
            this.startOffsets = startOffsets;
            this.endOffsets = endOffsets;
            this.payloads = payloads;
            this.doc = -1;
            didNext = false;
            nextPos = 0;
        }

        public override BytesRef GetPayload()
        {
            return payloads == null ? null : payloads[nextPos - 1];
        }

        public override int NextPosition()
        {
            if (positions != null)
            {
                if (Asserts.Enabled && !(nextPos < positions.Length))
                    throw new InvalidOperationException("nextPosition() called more than freq() times!");
                return positions[nextPos++];
            }
            else
            {
                if (Asserts.Enabled && !(nextPos < startOffsets.Length))
                    throw new InvalidOperationException("nextPosition() called more than freq() times!");
                nextPos++;
                return -1;
            }
        }

        public override int StartOffset()
        {
            if (startOffsets == null)
            {
                return -1;
            }
            else
            {
                return startOffsets[nextPos - 1];
            }
        }

        public override int EndOffset()
        {
            if (endOffsets == null)
            {
                return -1;
            }
            else
            {
                return endOffsets[nextPos - 1];
            }
        }

        public override long Cost()
        {
            return 1;
        }
    }

    public override string ToString()
    {
        return GetType().GetSimpleName();
    }

    public override void CheckIntegrity(MergePolicy.OneMerge merge)
    {
    }
}