using Lucene.Codecs;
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

namespace Lucene.Analysis.Morph;
public abstract class BinaryDictionary
{
    public static readonly string DICT_FILENAME_SUFFIX = "$buffer.dat";
    public static readonly string TARGETMAP_FILENAME_SUFFIX = "$targetMap.dat";
    public static readonly string POSDICT_FILENAME_SUFFIX = "$posDict.dat";
}
public abstract class BinaryDictionary<T> : Dictionary<T>
    where T : MorphData
{
    private readonly int[] targetMapOffsets, targetMap;
    protected readonly Special.ByteBuffer buffer;
    protected BinaryDictionary(IOSupplier<System.IO.Stream> targetMapResource, IOSupplier<System.IO.Stream> dictResource, string targetMapCodecHeader, string dictCodecHeader, int dictCodecVersion)
    {
        using (System.IO.Stream mapIS = new System.IO.BufferedStream(targetMapResource()))
        {
            Lucene.Store.DataInput @in = new InputStreamDataInput(mapIS);
            CodecUtil.CheckHeader(@in, targetMapCodecHeader, dictCodecVersion, dictCodecVersion);
            this.targetMap = new int[@in.ReadVInt()];
            this.targetMapOffsets = new int[@in.ReadVInt()];
            PopulateTargetMap(@in, this.targetMap, this.targetMapOffsets);
        }

        // no buffering here, as we load in one large buffer
        using (System.IO.Stream dictIS = dictResource())
        {
            Lucene.Store.DataInput @in = new InputStreamDataInput(dictIS);
            CodecUtil.CheckHeader(@in, dictCodecHeader, dictCodecVersion, dictCodecVersion);
            int size = @in.ReadVInt();
            Special.ByteBuffer tmpBuffer = Special.ByteBuffer.Wrap(new byte[size]);
            ReadableByteChannel channel = Channels.NewChannel<ReadableByteChannel>(dictIS);
            int read = channel.Read(tmpBuffer);
            if (read != size)
            {
                throw new System.IO.EndOfStreamException("Cannot read whole dictionary");
            }

            this.buffer = tmpBuffer.AsReadOnlyBuffer();
        }
    }

    private static void PopulateTargetMap(Lucene.Store.DataInput @in, int[] targetMap, int[] targetMapOffsets)
    {
        int accum = 0, sourceId = 0;
        for (int ofs = 0; ofs < targetMap.Length; ofs++)
        {
            int val = @in.ReadVInt();
            if ((val & 0x01) != 0)
            {
                targetMapOffsets[sourceId] = ofs;
                sourceId++;
            }

            accum += val >>> 1;
            targetMap[ofs] = accum;
        }

        if (sourceId + 1 != targetMapOffsets.Length)
            throw new System.IO.IOException("targetMap file format broken; targetMap.length=" + targetMap.Length + ", targetMapOffsets.length=" + targetMapOffsets.Length + ", sourceId=" + sourceId);
        targetMapOffsets[sourceId] = targetMap.Length;
    }

    public virtual void LookupWordIds(int sourceId, IntsRef @ref)
    {
        @ref.ints = targetMap;
        @ref.offset = targetMapOffsets[sourceId];
        // targetMapOffsets always has one more entry pointing behind last:
        @ref.length = targetMapOffsets[sourceId + 1] - @ref.offset;
    }

    public abstract T GetMorphAttributes();
}