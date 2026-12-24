using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// Implementation class for buffered <see cref="IndexOutput"/> that writes to an <see cref="Stream"/>.
/// </summary>
public class OutputStreamIndexOutput : IndexOutput
{
    private readonly CRC32 crc = new CRC32();
    private readonly XBufferedOutputStream os;
    private long bytesWritten = 0L;
    private bool flushedOnClose = false;
    /// <summary>
    /// Creates a new <see cref="Lucene.Store.OutputStreamIndexOutput"/> with the given buffer size.
    /// </summary>
    /// <param name="bufferSize">the buffer size in bytes used to buffer writes internally.</param>
    /// <exception cref="ArgumentException">if the given buffer size is less than <c><c>long.BYTES</c></c></exception>
    public OutputStreamIndexOutput(string resourceDescription, string name, Stream @out, int bufferSize) : base(resourceDescription, name)
    {
        if (bufferSize < sizeof(long))
        {
            throw new ArgumentException("Buffer size too small, need: " + sizeof(long));
        }

        this.os = new XBufferedOutputStream(new CheckedOutputStream(@out, crc), bufferSize);
    }

    public override void WriteByte(byte b)
    {
        os.Write(b);
        bytesWritten++;
    }

    public override void WriteBytes(byte[] b, int offset, int length)
    {
        os.Write(b, offset, length);
        bytesWritten += length;
    }

    public override void WriteShort(short i)
    {
        os.WriteShort(i);
        bytesWritten += sizeof(short);
    }

    public override void WriteInt(int i)
    {
        os.WriteInt(i);
        bytesWritten += sizeof(int);
    }

    public override void WriteLong(long i)
    {
        os.WriteLong(i);
        bytesWritten += sizeof(long);
    }

    public override void Dispose()
    {
        using (Stream o = os)
        {
            // We want to make sure that os.flush() was running before close:
            // BufferedOutputStream may ignore IOExceptions while flushing on close().
            // We keep this also in Java 8, although it claims to be fixed there,
            // because there are more bugs around this! See:
            // # https://bugs.openjdk.java.net/browse/JDK-7015589
            // # https://bugs.openjdk.java.net/browse/JDK-8054565
            if (!flushedOnClose)
            {
                // set this BEFORE calling flush!
                flushedOnClose = true;
                o.Flush();
            }
        }
    }

    public override long GetFilePointer()
    {
        return bytesWritten;
    }

    public override long GetChecksum()
    {
        os.Flush();
        return crc.GetValue();
    }

    /// <summary>
    /// This subclass is an optimization for writing primitives. Don't use outside of this class!
    /// </summary>
    private sealed class XBufferedOutputStream : JavaBufferedStream
    {
        internal XBufferedOutputStream(Stream @out, int size) : base(@out, size)
        {
        }

        private void FlushIfNeeded(int len)
        {
            if (len > buf.Length - count)
            {
                Flush();
            }
        }

        internal void WriteShort(short i)
        {
            FlushIfNeeded(sizeof(short));
            BitUtil.VH_LE_SHORT.Set(buf, count, i);
            count += sizeof(short);
        }

        internal void WriteInt(int i)
        {
            FlushIfNeeded(sizeof(int));
            BitUtil.VH_LE_INT.Set(buf, count, i);
            count += sizeof(int);
        }

        internal void WriteLong(long i)
        {
            FlushIfNeeded(sizeof(long));
            BitUtil.VH_LE_LONG.Set(buf, count, i);
            count += sizeof(long);
        }

        public override void Write(int b)
        {
            // override single byte write to avoid synchronization overhead now that JEP374 removed biased
            // locking
            byte[] buffer = buf;
            int count = this.count;
            if (count >= buffer.Length)
            {
                base.Write(b);
            }
            else
            {
                buffer[count] = (byte)b;
                this.count = count + 1;
            }
        }

        public override void Write(byte[] b, int off, int len)
        {
            if (len > buf.Length - count)
            {
                base.Write(b, off, len);
            }
            else
            {
                Array.Copy(b, off, buf, count, len);
                count += len;
            }
        }
    }
}
