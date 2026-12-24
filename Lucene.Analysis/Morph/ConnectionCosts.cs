using Lucene.Codecs;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Analysis.Morph;

/// <summary>
/// n-gram connection cost data
/// </summary>
public abstract class ConnectionCosts
{
    public static readonly string FILENAME_SUFFIX = ".dat";
    private readonly ByteBuffer buffer;
    private readonly int forwardSize;
    protected ConnectionCosts(IOSupplier<Stream> connectionCostResource, string connectionCostsCodecHeader, int dictCodecVersion)
    {
        using (Stream @is = new BufferedStream(connectionCostResource()))
        {
            DataInput @in = new InputStreamDataInput(@is);
            CodecUtil.CheckHeader(@in, connectionCostsCodecHeader, dictCodecVersion, dictCodecVersion);
            forwardSize = @in.ReadVInt();
            int backwardSize = @in.ReadVInt();
            int size = forwardSize * backwardSize;
            // copy the matrix into a direct byte buffer
            ByteBuffer tmpBuffer = ByteBuffer.Wrap(new byte[size * 2]);
            int accum = 0;
            for (int j = 0; j < backwardSize; j++)
            {
                for (int i = 0; i < forwardSize; i++)
                {
                    accum += @in.ReadZInt();
                    tmpBuffer.PutShort((short)accum);
                }
            }

            buffer = tmpBuffer.AsReadOnlyBuffer();
        }
    }

    public virtual int Get(int forwardId, int backwardId)
    {
        // map 2d matrix into a single dimension short array
        int offset = (backwardId * forwardSize + forwardId) * 2;
        return buffer.GetShort(offset);
    }
}
