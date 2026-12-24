using J2N;
using Lucene.Codecs;
using Lucene.Store;

namespace Lucene.Analysis.Morph;

public sealed class ConnectionCostsWriter<T>
{
    private readonly Type implClazz;
    private readonly Special.ByteBuffer costs; // array is backward IDs first since get is called using the same backward ID
    // consecutively. maybe doesn't matter.
    private readonly int forwardSize;
    private readonly int backwardSize;
    /// <summary>
    /// Constructor for building. TODO: remove write access
    /// </summary>
    public ConnectionCostsWriter(Type implClazz, int forwardSize, int backwardSize)
    {
        this.implClazz = implClazz;
        this.forwardSize = forwardSize;
        this.backwardSize = backwardSize;
        this.costs = Special.ByteBuffer.Wrap(new byte[2 * backwardSize * forwardSize]);
    }

    public void Add(int forwardId, int backwardId, int cost)
    {
        int offset = (backwardId * forwardSize + forwardId) * 2;
        costs.PutShort(offset, (short)(cost));
    }

    private string GetBaseFileName()
    {
        return implClazz.GetName().Replace('.', '/');
    }

    public void Write(System.IO.DirectoryInfo baseDir, string connectionCostsCodecHeader, int dictCodecVersion)
    {
        Files.CreateDirectories(baseDir);
        string fileName = GetBaseFileName() + ConnectionCosts.FILENAME_SUFFIX;
        using (System.IO.Stream os = Files.NewOutputStream(baseDir.Resolve(fileName)))
        using (System.IO.Stream bos = new System.IO.BufferedStream(os))
        {
            Lucene.Store.DataOutput @out = new OutputStreamDataOutput(bos);
            CodecUtil.WriteHeader(@out, connectionCostsCodecHeader, dictCodecVersion);
            @out.WriteVInt(forwardSize);
            @out.WriteVInt(backwardSize);
            int last = 0;
            for (int i = 0; i < costs.Limit / 2; i++)
            {
                short cost = costs.GetShort(i * 2);
                int delta = (int)(cost) - last;
                @out.WriteZInt(delta);
                last = cost;
            }
        }
    }
}
