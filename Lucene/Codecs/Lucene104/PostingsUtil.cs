using Lucene.Internal.Vectorization;
using Lucene.Store;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// Utility class to encode/decode postings block.
/// </summary>
internal sealed class PostingsUtil
{
    /// <summary>
    /// Read values that have been written using variable-length encoding and group-varint encoding
    /// instead of bit-packing.
    /// </summary>
    internal static void ReadVIntBlock(IndexInput docIn, int[] docBuffer, int[] freqBuffer, int num, bool indexHasFreq, bool decodeFreq)
    {
        var bytes = new StreamedPostings(new PostingDecodingUtil(docIn));
        ReadVIntBlock(ref bytes, docBuffer, freqBuffer, num, indexHasFreq, decodeFreq);
    }

    internal static void ReadVIntBlock<T>(ref T docIn, int[] docBuffer, int[] freqBuffer, int num, bool indexHasFreq, bool decodeFreq)
        where T : IPostingsBytes, allows ref struct
    {
        docIn.ReadGroupVInts(docBuffer, num);
        if (indexHasFreq && decodeFreq)
        {
            for (int i = 0; i < num; ++i)
            {
                freqBuffer[i] = docBuffer[i] & 0x01;
                docBuffer[i] >>>= 1;
                if (freqBuffer[i] == 0)
                {
                    freqBuffer[i] = docIn.ReadVInt();
                }
            }
        }
        else if (indexHasFreq)
        {
            for (int i = 0; i < num; ++i)
            {
                docBuffer[i] >>>= 1;
            }
        }
    }

    /// <summary>
    /// Write freq buffer with variable-length encoding and doc buffer with group-varint encoding.
    /// </summary>
    internal static void WriteVIntBlock(DataOutput docOut, int[] docBuffer, int[] freqBuffer, int num, bool writeFreqs)
    {
        if (writeFreqs)
        {
            for (int i = 0; i < num; i++)
            {
                docBuffer[i] = (int)((docBuffer[i] << 1) | (freqBuffer[i] == 1 ? 1L : 0L));
            }
        }

        docOut.WriteGroupVInts(docBuffer, num);
        if (writeFreqs)
        {
            for (int i = 0; i < num; i++)
            {
                int freq = freqBuffer[i];
                if (freq != 1)
                {
                    docOut.WriteVInt(freq);
                }
            }
        }
    }
}
