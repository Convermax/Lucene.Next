using Lucene.Codecs;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Analysis.Morph;

/// <summary>
/// Abstract dictionary base class.
/// </summary>
public abstract class BinaryDictionary
{
    public static readonly string DICT_FILENAME_SUFFIX = "$buffer.dat";
    public static readonly string TARGETMAP_FILENAME_SUFFIX = "$targetMap.dat";
    public static readonly string POSDICT_FILENAME_SUFFIX = "$posDict.dat";
}

/// <summary>
/// Abstract dictionary base class.
/// </summary>
public abstract class BinaryDictionary<T> : IDictionary<T>
    where T : IMorphData
{
    private readonly int[] targetMapOffsets, targetMap;
    protected readonly ByteBuffer buffer;
    protected BinaryDictionary(IOSupplier<Stream> targetMapResource, IOSupplier<Stream> dictResource, string targetMapCodecHeader, string dictCodecHeader, int dictCodecVersion)
    {
        using (Stream mapIS = new BufferedStream(targetMapResource()))
        {
            DataInput @in = new InputStreamDataInput(mapIS);
            CodecUtil.CheckHeader(@in, targetMapCodecHeader, dictCodecVersion, dictCodecVersion);
            this.targetMap = new int[@in.ReadVInt()];
            this.targetMapOffsets = new int[@in.ReadVInt()];
            PopulateTargetMap(@in, this.targetMap, this.targetMapOffsets);
        }

        // no buffering here, as we load in one large buffer
        using (Stream dictIS = dictResource())
        {
            DataInput @in = new InputStreamDataInput(dictIS);
            CodecUtil.CheckHeader(@in, dictCodecHeader, dictCodecVersion, dictCodecVersion);
            int size = @in.ReadVInt();
            ByteBuffer tmpBuffer = ByteBuffer.Wrap(new byte[size]);
            ReadableByteChannel channel = Channels.NewChannel<ReadableByteChannel>(dictIS);
            int read = channel.Read(tmpBuffer);
            if (read != size)
            {
                throw new EndOfStreamException("Cannot read whole dictionary");
            }

            this.buffer = tmpBuffer.AsReadOnlyBuffer();
        }
    }

    private static void PopulateTargetMap(DataInput @in, int[] targetMap, int[] targetMapOffsets)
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
            throw new IOException("targetMap file format broken; targetMap.length=" + targetMap.Length + ", targetMapOffsets.length=" + targetMapOffsets.Length + ", sourceId=" + sourceId);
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
