using Org.Apache.Lucene.Codecs.Uniformsplit;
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

namespace Org.Apache.Lucene.Tests.Codecs.Uniformsplit;
public class Rot13CypherTestUtil
{
    private static readonly int ENCODING_OFFSET = 7;
    private static readonly int ENCODING_ROTATION = 13;
    public static byte[] Encode(Org.Apache.Lucene.Store.DataInput bytesInput, int length)
    {
        byte[] encodedBytes = new byte[length + ENCODING_OFFSET];
        for (int i = 0; i < length; i++)
        {
            encodedBytes[i + ENCODING_OFFSET] = (byte)((bytesInput.ReadByte() + ENCODING_ROTATION));
        }

        return encodedBytes;
    }

    public static byte[] Decode(Org.Apache.Lucene.Store.DataInput bytesInput, long length)
    {
        length -= ENCODING_OFFSET;
        bytesInput.SkipBytes(ENCODING_OFFSET);
        byte[] decodedBytes = new byte[Math.ToIntExact(length)];
        for (int i = 0; i < length; i++)
        {
            decodedBytes[i] = (byte)((bytesInput.ReadByte() - ENCODING_ROTATION));
        }

        return decodedBytes;
    }

    public static BlockEncoder GetBlockEncoder()
    {
        return ((blockBytes, length) =>
        {
            byte[] encodedBytes = Rot13CypherTestUtil.Encode(blockBytes, Math.ToIntExact(length));
            return new AnonymousWritableBytes(encodedBytes);
        });
    }

    private sealed class AnonymousWritableBytes : BlockEncoder.WritableBytes
    {
        public long Size()
        {
            return encodedBytes.length;
        }

        public void WriteTo(Org.Apache.Lucene.Store.DataOutput dataOutput)
        {
            dataOutput.WriteBytes(encodedBytes, 0, encodedBytes.length);
        }

        private readonly byte[] encodedBytes;
        public AnonymousWritableBytes(byte[] encodedBytes)
        {
            this.encodedBytes = encodedBytes;
        }
    }

    public static BlockDecoder GetBlockDecoder()
    {
        return ((blockBytes, length) => new BytesRef(Rot13CypherTestUtil.Decode(blockBytes, length)));
    }
}