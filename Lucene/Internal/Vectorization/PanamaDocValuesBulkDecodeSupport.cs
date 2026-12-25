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

namespace Lucene.Internal.Vectorization;

/// <summary>
/// Panama Vector API implementation of <see cref="IDocValuesBulkDecodeSupport"/>.
/// </summary>
internal sealed class PanamaDocValuesBulkDecodeSupport : IDocValuesBulkDecodeSupport
{
    internal static readonly PanamaDocValuesBulkDecodeSupport INSTANCE = new PanamaDocValuesBulkDecodeSupport();
    private static readonly VectorSpecies<byte> BYTE_SPECIES = ByteVector.SPECIES_PREFERRED;
    private PanamaDocValuesBulkDecodeSupport()
    {
    }

    public void DecodeByteAligned(byte[] bytes, int bytesOffset, int bitsPerValue, long[] values, int valuesOffset, int count)
    {
        if (bitsPerValue != (sizeof(long) * 8) || ByteOrder.NativeOrder != ByteOrder.LittleEndian || BYTE_SPECIES.VectorByteSize() < 32)
        {
            DefaultDocValuesBulkDecodeSupport.INSTANCE.DecodeByteAligned(bytes, bytesOffset, bitsPerValue, values, valuesOffset, count);
            return;
        }

        int valuesPerVector = BYTE_SPECIES.VectorByteSize() / sizeof(long);
        int loopBound = count - count % valuesPerVector;
        int i = 0;
        for (; i < loopBound; i += valuesPerVector)
        {
            ByteVector.FromArray(BYTE_SPECIES, bytes, bytesOffset + i * sizeof(long)).ReinterpretAsLongs().IntoArray(values, valuesOffset + i);
        }

        if (i < count)
        {
            DefaultDocValuesBulkDecodeSupport.INSTANCE.DecodeByteAligned(bytes, bytesOffset + i * sizeof(long), bitsPerValue, values, valuesOffset + i, count - i);
        }
    }
}
