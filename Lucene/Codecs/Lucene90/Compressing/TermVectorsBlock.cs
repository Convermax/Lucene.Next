using System.Buffers.Binary;
using Lucene.Codecs.Compressing;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Packed;
using static Lucene.Codecs.Lucene90.Compressing.Lucene90CompressingTermVectorsWriter;

namespace Lucene.Codecs.Lucene90.Compressing;

/// <summary>
/// A whole block of term vectors in memory, for a merge that takes its documents one after the other. Java has no such class: there
/// <see cref="Lucene90CompressingTermVectorsReader.Get"/> decodes the lengths and positions of all documents of a block again for each of them, and
/// the writer spells out every term to find the prefix that was in the file already.
/// </summary>
internal sealed class TermVectorsBlock(Lucene90CompressingTermVectorsReader reader)
{
    private readonly IndexInput stream = reader.VectorsStream;
    private readonly BlockPackedReaderIterator packed = new(reader.VectorsStream, reader.PackedIntsVersion, PackedBlockSize, 0);
    private readonly Decompressor decompressor = reader.CompressionMode.NewDecompressor();
    private byte[] scratch = [];
    private int docBase, docs;

    // of each document, and one more: its first field, and where its bytes begin
    private int[] firstField = [], firstByte = [];

    // of each field, the last three with one more: its number, its flags, its first term, where its positions and offsets, and its payloads begin
    private int[] numbers = [], flags = [], firstTerm = [], firstPosition = [], firstOffset = [], firstPayload = [];

    // of each term
    private int[] prefixLengths = [], suffixLengths = [], freqs = [];

    // of each occurrence. As the writer takes them, not as the file has them: counted from the start of the text
    private int[] positions = [], startOffsets = [], lengths = [], payloadLengths = [];

    // of each document the suffixes of its terms, then its payloads
    private readonly BytesRef bytes = new();

    /// <summary>
    /// Whether a document is in the block that was read last.
    /// </summary>
    internal bool IsLoaded(int docID) => docBase <= docID && docID < docBase + docs;

    /// <summary>
    /// Makes sure that a document is in memory, and returns its place in the block.
    /// </summary>
    internal int Load(int docID)
    {
        if (!IsLoaded(docID))
        {
            Read(docID);
        }

        return docID - docBase;
    }

    internal int FirstField(int doc) => firstField[doc];

    internal int Number(int field) => numbers[field];

    internal int Flags(int field) => flags[field];

    internal ReadOnlySpan<int> PrefixLengths(int field) => Of(field, firstTerm, prefixLengths);

    internal ReadOnlySpan<int> SuffixLengths(int field) => Of(field, firstTerm, suffixLengths);

    internal ReadOnlySpan<int> Freqs(int field) => Of(field, firstTerm, freqs);

    internal ReadOnlySpan<int> Positions(int field) => Of(field, firstPosition, positions);

    internal ReadOnlySpan<int> StartOffsets(int field) => Of(field, firstOffset, startOffsets);

    internal ReadOnlySpan<int> Lengths(int field) => Of(field, firstOffset, lengths);

    internal ReadOnlySpan<int> PayloadLengths(int field) => Of(field, firstPayload, payloadLengths);

    internal BytesRef Bytes(int doc) => new(bytes.Bytes, bytes.Offset + firstByte[doc], firstByte[doc + 1] - firstByte[doc]);

    private static ReadOnlySpan<int> Of(int field, int[] first, int[] values) => values.AsSpan(first[field], first[field + 1] - first[field]);

    private void Read(int docID)
    {
        stream.Seek(reader.IndexReader.GetStartPointer(docID));
        docBase = stream.ReadVInt();
        docs = stream.ReadVInt() >>> 1;
        if (!IsLoaded(docID) || docBase + docs > reader.NumDocs)
        {
            string found = "docBase=" + docBase + ",chunkDocs=" + docs + ",doc=" + docID;
            docs = 0;
            throw new CorruptIndexException(found, stream);
        }

        Room(ref firstField, docs + 1);
        Room(ref firstByte, docs + 1);
        if (docs == 1)
        {
            firstField[1] = stream.ReadVInt();
        }
        else
        {
            packed.Reset(stream, docs);
            for (int i = 0; i < docs; i++)
            {
                firstField[i + 1] = firstField[i] + (int)packed.Next();
            }
        }

        int fields = firstField[docs];
        if (fields == 0)
        {
            Array.Clear(firstByte, 0, docs + 1);
            return;
        }

        int[] distinct = ReadFieldNumbers();
        ReadFields(fields, distinct);
        int terms = firstTerm[fields];
        ReadPacked(ref prefixLengths, terms);
        ReadPacked(ref suffixLengths, terms);
        ReadPacked(ref freqs, terms);
        for (int i = 0; i < terms; i++)
        {
            freqs[i]++;
        }

        ReadOccurrences(fields, distinct);
        ReadBytes();
    }

    private int[] ReadFieldNumbers()
    {
        int token = stream.ReadByte() & 0xFF;
        int distinct = token >>> 5;
        if (distinct == 0x07)
        {
            distinct += stream.ReadVInt();
        }

        int[] result = new int[distinct + 1];
        PackedInts.IReaderIterator iterator = PackedInts.GetReaderIteratorNoHeader(stream, PackedInts.Format.Packed, reader.PackedIntsVersion, result.Length, token & 0x1F, 1);
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = (int)iterator.Next();
        }

        return result;
    }

    private void ReadFields(int fields, int[] distinct)
    {
        Room(ref numbers, fields);
        ReadDirect(numbers, fields, DirectWriter.BitsRequired(distinct.Length - 1)); // for now the place in "distinct"
        Room(ref flags, fields);
        int flagsFormat = stream.ReadVInt();
        switch (flagsFormat)
        {
            case 0:
                int[] flagsOfDistinct = new int[distinct.Length];
                ReadDirect(flagsOfDistinct, distinct.Length, FlagsBits);
                for (int i = 0; i < fields; i++)
                {
                    flags[i] = flagsOfDistinct[numbers[i]];
                }

                break;
            case 1:
                ReadDirect(flags, fields, FlagsBits);
                break;
            default:
                throw new InvalidOperationException("Unknown flags format: " + flagsFormat + " in " + stream);
        }

        Room(ref firstTerm, fields + 1);
        int bitsRequired = stream.ReadVInt();
        ReadDirect(firstTerm, fields, bitsRequired); // for now the number of its terms
        AddUp(firstTerm, fields);
    }

    private void ReadOccurrences(int fields, int[] distinct)
    {
        Room(ref firstPosition, fields + 1);
        Room(ref firstOffset, fields + 1);
        Room(ref firstPayload, fields + 1);
        for (int i = 0; i < fields; i++)
        {
            int sum = 0;
            foreach (int freq in Freqs(i))
            {
                sum += freq;
            }

            firstPosition[i] = (flags[i] & Lucene90CompressingTermVectorsWriter.positions) != 0 ? sum : 0;
            firstOffset[i] = (flags[i] & Offsets) != 0 ? sum : 0;
            firstPayload[i] = (flags[i] & Payloads) != 0 ? sum : 0;
        }

        AddUp(firstPosition, fields);
        AddUp(firstOffset, fields);
        AddUp(firstPayload, fields);
        if (firstPosition[fields] > 0)
        {
            ReadPacked(ref positions, firstPosition[fields]);
        }

        if (firstOffset[fields] > 0)
        {
            float[] charsPerTerm = new float[distinct.Length];
            for (int i = 0; i < charsPerTerm.Length; i++)
            {
                charsPerTerm[i] = BitConverter.Int32BitsToSingle(stream.ReadInt());
            }

            ReadPacked(ref startOffsets, firstOffset[fields]);
            ReadPacked(ref lengths, firstOffset[fields]);
            for (int i = 0; i < fields; i++)
            {
                if ((flags[i] & Offsets) != 0)
                {
                    DecodeOffsets(i, charsPerTerm[numbers[i]]);
                }
            }
        }

        for (int i = 0; i < fields; i++)
        {
            if ((flags[i] & Lucene90CompressingTermVectorsWriter.positions) != 0)
            {
                DecodePositions(i);
            }

            numbers[i] = distinct[numbers[i]];
        }

        if (firstPayload[fields] > 0)
        {
            ReadPacked(ref payloadLengths, firstPayload[fields]);
        }
    }

    private void DecodePositions(int field)
    {
        int at = firstPosition[field];
        foreach (int freq in Freqs(field))
        {
            for (int k = 1; k < freq; k++)
            {
                positions[at + k] += positions[at + k - 1];
            }

            at += freq;
        }
    }

    private void DecodeOffsets(int field, float charsPerTerm)
    {
        int from = firstOffset[field], to = firstOffset[field + 1];
        if ((flags[field] & Lucene90CompressingTermVectorsWriter.positions) != 0)
        {
            // while the positions still say how far each is from the one before
            for (int i = from, k = firstPosition[field]; i < to; i++, k++)
            {
                startOffsets[i] += (int)(charsPerTerm * positions[k]);
            }
        }

        for (int term = firstTerm[field], at = from; term < firstTerm[field + 1]; term++)
        {
            int length = prefixLengths[term] + suffixLengths[term];
            lengths[at] += length;
            for (int k = 1; k < freqs[term]; k++)
            {
                startOffsets[at + k] += startOffsets[at + k - 1];
                lengths[at + k] += length;
            }

            at += freqs[term];
        }
    }

    private void ReadBytes()
    {
        for (int doc = 0; doc < docs; doc++)
        {
            int from = firstField[doc], to = firstField[doc + 1], sum = 0;
            for (int term = firstTerm[from]; term < firstTerm[to]; term++)
            {
                sum += suffixLengths[term];
            }

            for (int payload = firstPayload[from]; payload < firstPayload[to]; payload++)
            {
                sum += payloadLengths[payload];
            }

            firstByte[doc + 1] = firstByte[doc] + sum;
        }

        decompressor.Decompress(stream, firstByte[docs], 0, firstByte[docs], bytes);
    }

    private void ReadPacked(ref int[] to, int count)
    {
        Room(ref to, count);
        packed.Reset(stream, count);
        for (int i = 0; i < count;)
        {
            LongsRef next = packed.Next(count - i);
            foreach (long value in next.Longs.AsSpan(next.Offset, next.Length))
            {
                to[i++] = (int)value;
            }
        }
    }

    // what a DirectWriter wrote, with the number of bytes in front
    private void ReadDirect(int[] to, int count, int bitsPerValue)
    {
        int length = stream.ReadVInt();
        if (scratch.Length < length + sizeof(ulong))
        {
            scratch = new byte[ArrayUtil.Oversize(length + sizeof(ulong), 1)];
        }

        stream.ReadBytes(scratch, 0, length);
        ulong mask = ulong.MaxValue >>> (64 - bitsPerValue);
        for (int i = 0; i < count; i++)
        {
            long bit = (long)i * bitsPerValue;
            to[i] = (int)(BinaryPrimitives.ReadUInt64LittleEndian(scratch.AsSpan((int)(bit >>> 3))) >>> (int)(bit & 7) & mask);
        }
    }

    // turns numbers into the places where they begin, when they lie one after the other
    private static void AddUp(int[] counts, int count)
    {
        int sum = 0;
        for (int i = 0; i < count; i++)
        {
            (counts[i], sum) = (sum, sum + counts[i]);
        }

        counts[count] = sum;
    }

    private static void Room(ref int[] array, int count)
    {
        if (array.Length < count)
        {
            array = new int[ArrayUtil.Oversize(count, sizeof(int))];
        }
    }
}
