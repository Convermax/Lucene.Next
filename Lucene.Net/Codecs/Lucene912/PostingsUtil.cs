using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Lucene912;
internal sealed class PostingsUtil
{
    /// <summary>
    /// Read values that have been written using variable-length encoding and group-varint encoding
    /// instead of bit-packing.
    /// </summary>
    internal static void ReadVIntBlock(IndexInput docIn, long[] docBuffer, long[] freqBuffer, int num, bool indexHasFreq, bool decodeFreq)
    {
        GroupVIntUtil.ReadGroupVInts(docIn, docBuffer, num);
        if (indexHasFreq && decodeFreq)
        {
            for (int i = 0; i < num; ++i)
            {
                freqBuffer[i] = docBuffer[i] & 0x01;
                docBuffer[i] >>= 1;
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
                docBuffer[i] >>= 1;
            }
        }
    }

    /// <summary>
    /// Write freq buffer with variable-length encoding and doc buffer with group-varint encoding.
    /// </summary>
    internal static void WriteVIntBlock(Org.Apache.Lucene.Store.DataOutput docOut, long[] docBuffer, long[] freqBuffer, int num, bool writeFreqs)
    {
        if (writeFreqs)
        {
            for (int i = 0; i < num; i++)
            {
                docBuffer[i] = (docBuffer[i] << 1) | (freqBuffer[i] == 1 ? 1 : 0);
            }
        }

        docOut.WriteGroupVInts(docBuffer, num);
        if (writeFreqs)
        {
            for (int i = 0; i < num; i++)
            {
                int freq = (int)(freqBuffer[i]);
                if (freq != 1)
                {
                    docOut.WriteVInt(freq);
                }
            }
        }
    }
}