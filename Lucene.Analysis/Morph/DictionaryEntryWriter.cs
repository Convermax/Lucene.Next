using Lucene.Codecs;
using Lucene.Store;

namespace Lucene.Analysis.Morph;

/// <summary>
/// Abstract writer class to write dictionary entries.
/// </summary>
public abstract class DictionaryEntryWriter
{
    protected ByteBuffer buffer;
    protected readonly IList<string> posDict;
    protected DictionaryEntryWriter(int size)
    {
        this.buffer = ByteBuffer.Wrap(new byte[size]);
        this.posDict = new List<string>();
    }

    /// <summary>
    /// Writes an entry.
    /// </summary>
    protected internal abstract int PutEntry(string[] entry);
    /// <summary>
    /// Flush POS dictionary data.
    /// </summary>
    protected abstract void WritePosDict(Stream bos, DataOutput @out);
    internal virtual void WritePosDict(DirectoryInfo path, string posDictCodecHeader, int dictCodecVersion)
    {
        Files.CreateDirectories(path.GetParent());
        using (Stream os = Files.NewOutputStream(path))
        using (Stream bos = new BufferedStream(os))
        {
            DataOutput @out = new OutputStreamDataOutput(bos);
            CodecUtil.WriteHeader(@out, posDictCodecHeader, dictCodecVersion);
            WritePosDict(bos, @out);
        }
    }

    internal virtual void WriteDictionary(DirectoryInfo path, string dictCodecHeader, int dictCodecVersion)
    {
        Files.CreateDirectories(path.GetParent());
        using (Stream os = Files.NewOutputStream(path))
        using (Stream bos = new BufferedStream(os))
        {
            DataOutput @out = new OutputStreamDataOutput(bos);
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
