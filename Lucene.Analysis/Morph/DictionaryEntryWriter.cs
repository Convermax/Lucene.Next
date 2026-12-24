using J2N;
using Lucene.Codecs;
using Lucene.Store;

namespace Lucene.Analysis.Morph;

public abstract class DictionaryEntryWriter
{
    protected Special.ByteBuffer buffer;
    protected readonly IList<string> posDict;
    protected DictionaryEntryWriter(int size)
    {
        this.buffer = Special.ByteBuffer.Wrap(new byte[size]);
        this.posDict = new List<string>();
    }

    /// <summary>
    /// Writes an entry.
    /// </summary>
    public abstract int PutEntry(string[] entry);
    /// <summary>
    /// Flush POS dictionary data.
    /// </summary>
    protected abstract void WritePosDict(System.IO.Stream bos, Lucene.Store.DataOutput @out);
    internal virtual void WritePosDict(System.IO.DirectoryInfo path, string posDictCodecHeader, int dictCodecVersion)
    {
        Files.CreateDirectories(path.GetParent());
        using (System.IO.Stream os = Files.NewOutputStream(path))
        using (System.IO.Stream bos = new System.IO.BufferedStream(os))
        {
            Lucene.Store.DataOutput @out = new OutputStreamDataOutput(bos);
            CodecUtil.WriteHeader(@out, posDictCodecHeader, dictCodecVersion);
            WritePosDict(bos, @out);
        }
    }

    internal virtual void WriteDictionary(System.IO.DirectoryInfo path, string dictCodecHeader, int dictCodecVersion)
    {
        Files.CreateDirectories(path.GetParent());
        using (System.IO.Stream os = Files.NewOutputStream(path))
        using (System.IO.Stream bos = new System.IO.BufferedStream(os))
        {
            Lucene.Store.DataOutput @out = new OutputStreamDataOutput(bos);
            CodecUtil.WriteHeader(@out, dictCodecHeader, dictCodecVersion);
            @out.WriteVInt(buffer.Position);
            WritableByteChannel channel = Channels.NewChannel<WritableByteChannel>(bos);
            // Write Buffer
            // set position to 0, set limit to current position
            buffer.Flip();
            channel.Write(buffer);
            if (Asserts.Enabled && !(buffer.Remaining == 0L))
                throw new InvalidOperationException("buffer.Remaining()==0L");
        }
    }

    /// <summary>
    /// Returns current word id.
    /// </summary>
    public virtual int CurrentPosition()
    {
        return buffer.Position;
    }
}
