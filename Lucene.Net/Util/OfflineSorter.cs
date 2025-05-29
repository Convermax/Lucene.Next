using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Util;
public class OfflineSorter
{
    /// <summary>
    /// Convenience constant for megabytes
    /// </summary>
    public static readonly long MB = 1024 * 1024;
    /// <summary>
    /// Convenience constant for gigabytes
    /// </summary>
    public static readonly long GB = MB * 1024;
    /// <summary>
    /// Minimum recommended buffer size for sorting.
    /// </summary>
    public static readonly long MIN_BUFFER_SIZE_MB = 32;
    /// <summary>
    /// Absolute minimum required buffer size for sorting.
    /// </summary>
    public static readonly long ABSOLUTE_MIN_SORT_BUFFER_SIZE = MB / 2;
    private static readonly string MIN_BUFFER_SIZE_MSG = "At least 0.5MB RAM buffer is needed";
    /// <summary>
    /// Maximum number of temporary files before doing an intermediate merge.
    /// </summary>
    public static readonly int MAX_TEMPFILES = 10;
    private readonly Org.Apache.Lucene.Store.Directory dir;
    private readonly int valueLength;
    private readonly string tempFileNamePrefix;
    private readonly ExecutorService exec;
    private readonly Semaphore partitionsInRAM;
    /// <summary>
    /// A bit more descriptive unit for constructors.
    /// </summary>
    /// <remarks>
    /// @see#automatic()
    /// @see#megabytes(long)
    /// </remarks>
    public sealed class BufferSize
    {
        internal readonly int bytes;
        private BufferSize(long bytes)
        {
            if (bytes > int.MaxValue)
            {
                throw new ArgumentException("Buffer too large for Java (" + (int.MaxValue / MB) + "MB max): " + bytes);
            }

            if (bytes < ABSOLUTE_MIN_SORT_BUFFER_SIZE)
            {
                throw new ArgumentException(MIN_BUFFER_SIZE_MSG + ": " + bytes);
            }

            this.bytes = (int)(bytes);
        }

        /// <summary>
        /// Creates a {@link BufferSize} in MB. The given values must be &gt; 0 and &lt; 2048.
        /// </summary>
        public static BufferSize Megabytes(long mb)
        {
            return new BufferSize(mb * MB);
        }

        /// <summary>
        /// Approximately half of the currently available free heap, but no less than {@link
        /// #ABSOLUTE_MIN_SORT_BUFFER_SIZE}. However if current heap allocation is insufficient or if
        /// there is a large portion of unallocated heap-space available for sorting consult with max
        /// allowed heap size.
        /// </summary>
        public static BufferSize Automatic()
        {
            Runtime rt = Runtime.GetRuntime();
            // take sizes in "conservative" order
            // max allocated
            long max = rt.MaxMemory();
            // currently allocated
            long total = rt.TotalMemory();
            // unused portion of currently allocated
            long free = rt.FreeMemory();
            long totalAvailableBytes = max - total + free;
            // by free mem (attempting to not grow the heap for this)
            long sortBufferByteSize = free / 2;
            long minBufferSizeBytes = MIN_BUFFER_SIZE_MB * MB;
            // let's see if we need/should to grow the heap
            if (sortBufferByteSize < minBufferSizeBytes || totalAvailableBytes > 10 * minBufferSizeBytes)
            {
                // there is enough mem for a reasonable buffer
                if (totalAvailableBytes / 2 > minBufferSizeBytes)
                {
                    // grow the heap
                    sortBufferByteSize = totalAvailableBytes / 2;
                }
                else
                {
                    // heap seems smallish lets be conservative fall back to the free/2
                    sortBufferByteSize = Math.Max(ABSOLUTE_MIN_SORT_BUFFER_SIZE, sortBufferByteSize);
                }
            }

            return new BufferSize(Math.Min(int.MaxValue, sortBufferByteSize));
        }
    }

    /// <summary>
    /// Sort info (debugging mostly).
    /// </summary>
    public class SortInfo
    {
        /// <summary>
        /// number of temporary files created when merging partitions
        /// </summary>
        public int tempMergeFiles;
        /// <summary>
        /// number of partition merges
        /// </summary>
        public int mergeRounds;
        /// <summary>
        /// number of lines of data read
        /// </summary>
        public long lineCount;
        /// <summary>
        /// time spent merging sorted partitions (in milliseconds)
        /// </summary>
        public readonly AtomicInt64 mergeTimeMS = new AtomicInt64();
        /// <summary>
        /// time spent sorting data (in milliseconds)
        /// </summary>
        public readonly AtomicInt64 sortTimeMS = new AtomicInt64();
        /// <summary>
        /// total time spent (in milliseconds)
        /// </summary>
        public long totalTimeMS;
        /// <summary>
        /// time spent in i/o read (in milliseconds)
        /// </summary>
        public long readTimeMS;
        /// <summary>
        /// read buffer size (in bytes)
        /// </summary>
        public readonly long bufferSize = this.pclass.ramBufferSize.bytes;
        /// <summary>
        /// create a new SortInfo (with empty statistics) for debugging
        /// </summary>
        public SortInfo()
        {
        }

        public override string ToString()
        {
            return String.Format(Locale.ROOT, "time=%.2f sec. total (%.2f reading, %.2f sorting, %.2f merging), lines=%d, temp files=%d, merges=%d, soft ram limit=%.2f MB", totalTimeMS / 1000.0D, readTimeMS / 1000.0D, sortTimeMS.Get() / 1000.0D, mergeTimeMS.Get() / 1000.0D, lineCount, tempMergeFiles, mergeRounds, (double)(bufferSize) / MB);
        }

        private readonly OfflineSorter pclass;
    }

    private readonly BufferSize ramBufferSize;
    internal Org.Apache.Lucene.Util.OfflineSorter.SortInfo sortInfo;
    private readonly int maxTempFiles;
    private readonly IComparer<BytesRef> comparator;
    /// <summary>
    /// Default comparator: sorts in binary (codepoint) order
    /// </summary>
    public static readonly IComparer<BytesRef> DEFAULT_COMPARATOR = Comparator.NaturalOrder();
    /// <summary>
    /// Defaults constructor.
    /// </summary>
    /// <remarks>@seeBufferSize#automatic()</remarks>
    public OfflineSorter(Org.Apache.Lucene.Store.Directory dir, string tempFileNamePrefix) : this(dir, tempFileNamePrefix, DEFAULT_COMPARATOR, BufferSize.Automatic(), MAX_TEMPFILES, -1, null, 0)
    {
    }

    /// <summary>
    /// Defaults constructor with a custom comparator.
    /// </summary>
    /// <remarks>@seeBufferSize#automatic()</remarks>
    public OfflineSorter(Org.Apache.Lucene.Store.Directory dir, string tempFileNamePrefix, IComparer<BytesRef> comparator) : this(dir, tempFileNamePrefix, comparator, BufferSize.Automatic(), MAX_TEMPFILES, -1, null, 0)
    {
    }

    /// <summary>
    /// All-details constructor. If {@code valueLength} is -1 (the default), the length of each value
    /// differs; otherwise, all values have the specified length. If you pass a non-null {@code
    /// ExecutorService} then it will be used to run sorting operations that can be run concurrently,
    /// and maxPartitionsInRAM is the maximum concurrent in-memory partitions. Thus the maximum
    /// possible RAM used by this class while sorting is {@code maxPartitionsInRAM * ramBufferSize}.
    /// </summary>
    public OfflineSorter(Org.Apache.Lucene.Store.Directory dir, string tempFileNamePrefix, IComparer<BytesRef> comparator, BufferSize ramBufferSize, int maxTempfiles, int valueLength, ExecutorService exec, int maxPartitionsInRAM)
    {
        if (exec != null)
        {
            this.exec = exec;
            if (maxPartitionsInRAM <= 0)
            {
                throw new ArgumentException("maxPartitionsInRAM must be > 0; got " + maxPartitionsInRAM);
            }
        }
        else
        {
            this.exec = new SameThreadExecutorService();
            maxPartitionsInRAM = 1;
        }

        this.partitionsInRAM = new Semaphore(maxPartitionsInRAM);
        if (ramBufferSize.bytes < ABSOLUTE_MIN_SORT_BUFFER_SIZE)
        {
            throw new ArgumentException(MIN_BUFFER_SIZE_MSG + ": " + ramBufferSize.bytes);
        }

        if (maxTempfiles < 2)
        {
            throw new ArgumentException("maxTempFiles must be >= 2");
        }

        if (valueLength != -1 && (valueLength == 0 || valueLength > short.MaxValue))
        {
            throw new ArgumentException("valueLength must be 1 .. " + short.MaxValue + "; got: " + valueLength);
        }

        this.valueLength = valueLength;
        this.ramBufferSize = ramBufferSize;
        this.maxTempFiles = maxTempfiles;
        this.comparator = comparator;
        this.dir = dir;
        this.tempFileNamePrefix = tempFileNamePrefix;
    }

    /// <summary>
    /// Returns the {@link Directory} we use to create temp files.
    /// </summary>
    public virtual Org.Apache.Lucene.Store.Directory GetDirectory()
    {
        return dir;
    }

    /// <summary>
    /// Returns the temp file name prefix passed to {@link Directory#createTempOutput} to generate
    /// temporary files.
    /// </summary>
    public virtual string GetTempFileNamePrefix()
    {
        return tempFileNamePrefix;
    }

    /// <summary>
    /// Sort input to a new temp file, returning its name.
    /// </summary>
    public virtual string Sort(string inputFileName)
    {
        sortInfo = new Org.Apache.Lucene.Util.OfflineSorter.SortInfo();
        long startMS = System.CurrentTimeMillis();
        IList<Future<Partition>> segments = new List();
        int[] levelCounts = new int[1];
        // So we can remove any partially written temp files on exception:
        TrackingDirectoryWrapper trackingDir = new TrackingDirectoryWrapper(dir);
        bool success = false;
        try
        {
            using (Org.Apache.Lucene.Util.OfflineSorter.ByteSequencesReader @is = GetReader(dir.OpenChecksumInput(inputFileName), inputFileName))
            {
                while (true)
                {
                    Partition part = ReadPartition(@is);
                    if (part.count == 0)
                    {
                        if (partitionsInRAM != null)
                        {
                            partitionsInRAM.Release();
                        }

                        if (!(part.exhausted))
                            Debug.Fail("part.exhausted");
                        break;
                    }

                    Callable<Partition> job = new SortPartitionTask(trackingDir, part);
                    segments.Add(exec.Submit(job));
                    sortInfo.tempMergeFiles++;
                    sortInfo.lineCount += part.count;
                    levelCounts[0]++;
                    // Handle intermediate merges; we need a while loop to "cascade" the merge when necessary:
                    int mergeLevel = 0;
                    while (levelCounts[mergeLevel] == maxTempFiles)
                    {
                        MergePartitions(trackingDir, segments);
                        if (mergeLevel + 2 > levelCounts.Length)
                        {
                            levelCounts = ArrayUtil.Grow(levelCounts, mergeLevel + 2);
                        }

                        levelCounts[mergeLevel + 1]++;
                        levelCounts[mergeLevel] = 0;
                        mergeLevel++;
                    }

                    if (part.exhausted)
                    {
                        break;
                    }
                }

                // TODO: we shouldn't have to do this?  Can't we return a merged reader to
                // the caller, who often consumes the result just once, instead?
                // Merge all partitions down to 1 (basically a forceMerge(1)):
                while (segments.Count > 1)
                {
                    MergePartitions(trackingDir, segments);
                }

                string result;
                if (segments.IsEmpty())
                {
                    using (Org.Apache.Lucene.Store.IndexOutput @out = trackingDir.CreateTempOutput(tempFileNamePrefix, "sort", IOContext.DEFAULT))
                    {
                        // Write empty file footer
                        CodecUtil.WriteFooter(@out);
                        result = @out.GetName();
                    }
                }
                else
                {
                    result = GetPartition(segments[0]).fileName;
                }

                // We should be explicitly removing all intermediate files ourselves unless there is an
                // exception:
                if (!(trackingDir.GetCreatedFiles().Count == 1 && trackingDir.GetCreatedFiles().Contains(result)))
                    Debug.Fail("trackingDir.GetCreatedFiles().Count==1&&trackingDir.GetCreatedFiles().Contains(result)");
                sortInfo.totalTimeMS = System.CurrentTimeMillis() - startMS;
                CodecUtil.CheckFooter(@is.@in);
                success = true;
                return result;
            }
        }
        catch (InterruptedException ie)
        {
            throw new ThreadInterruptedException(ie);
        }
        finally
        {
            if (success == false)
            {
                IOUtils.DeleteFilesIgnoringExceptions(trackingDir, trackingDir.GetCreatedFiles());
            }
        }
    }

    /// <summary>
    /// Called on exception, to check whether the checksum is also corrupt in this source, and add that
    /// information (checksum matched or didn't) as a suppressed exception.
    /// </summary>
    private void VerifyChecksum(Exception priorException, Org.Apache.Lucene.Util.OfflineSorter.ByteSequencesReader reader)
    {
        using (Org.Apache.Lucene.Store.ChecksumIndexInput @in = dir.OpenChecksumInput(reader.name))
        {
            CodecUtil.CheckFooter(@in, priorException);
        }
    }

    /// <summary>
    /// Merge the most recent {@code maxTempFile} partitions into a new partition.
    /// </summary>
    internal virtual void MergePartitions(Org.Apache.Lucene.Store.Directory trackingDir, IList<Future<Partition>> segments)
    {
        IList<Future<Partition>> segmentsToMerge;
        if (segments.Count > maxTempFiles)
        {
            segmentsToMerge = segments.SubList(segments.Count - maxTempFiles, segments.Count);
        }
        else
        {
            segmentsToMerge = segments;
        }

        sortInfo.mergeRounds++;
        MergePartitionsTask task = new MergePartitionsTask(trackingDir, new List(segmentsToMerge));
        segmentsToMerge.Clear();
        segments.Add(exec.Submit(task));
        sortInfo.tempMergeFiles++;
    }

    /// <summary>
    /// Holds one partition of items, either loaded into memory or based on a file.
    /// </summary>
    private class Partition
    {
        public readonly SortableBytesRefArray buffer;
        public readonly bool exhausted;
        public readonly long count;
        public readonly string fileName;
        /// <summary>
        /// A partition loaded into memory.
        /// </summary>
        public Partition(SortableBytesRefArray buffer, bool exhausted)
        {
            this.buffer = buffer;
            this.fileName = null;
            this.count = buffer.Count();
            this.exhausted = exhausted;
        }

        /// <summary>
        /// An on-disk partition.
        /// </summary>
        public Partition(string fileName, long count)
        {
            this.buffer = null;
            this.fileName = fileName;
            this.count = count;
            this.exhausted = true;
        }
    }

    /// <summary>
    /// Read in a single partition of data, setting isExhausted[0] to true if there are no more items.
    /// </summary>
    internal virtual Partition ReadPartition(Org.Apache.Lucene.Util.OfflineSorter.ByteSequencesReader reader)
    {
        if (partitionsInRAM != null)
        {
            partitionsInRAM.Acquire();
        }

        bool success = false;
        try
        {
            long start = System.CurrentTimeMillis();
            SortableBytesRefArray buffer;
            bool exhausted = false;
            if (valueLength != -1)
            {
                // fixed length case
                buffer = new FixedLengthBytesRefArray(valueLength);
                int limit = ramBufferSize.bytes / valueLength;
                for (int i = 0; i < limit; i++)
                {
                    BytesRef item = null;
                    try
                    {
                        item = reader.Next();
                    }
                    catch (Exception t)
                    {
                        VerifyChecksum(t, reader);
                    }

                    if (item == null)
                    {
                        exhausted = true;
                        break;
                    }

                    buffer.Append(item);
                }
            }
            else
            {
                Counter bufferBytesUsed = Counter.NewCounter();
                buffer = new BytesRefArray(bufferBytesUsed);
                while (true)
                {
                    BytesRef item = null;
                    try
                    {
                        item = reader.Next();
                    }
                    catch (Exception t)
                    {
                        VerifyChecksum(t, reader);
                    }

                    if (item == null)
                    {
                        exhausted = true;
                        break;
                    }

                    buffer.Append(item);
                    // Account for the created objects.
                    // (buffer slots do not account to buffer size.)
                    if (bufferBytesUsed.Get() > ramBufferSize.bytes)
                    {
                        break;
                    }
                }
            }

            sortInfo.readTimeMS += System.CurrentTimeMillis() - start;
            success = true;
            return new Partition(buffer, exhausted);
        }
        finally
        {
            if (success == false && partitionsInRAM != null)
            {
                partitionsInRAM.Release();
            }
        }
    }

    internal class FileAndTop
    {
        internal readonly int fd;
        internal BytesRef current;
        internal FileAndTop(int fd, BytesRef firstLine)
        {
            this.fd = fd;
            this.current = firstLine;
        }
    }

    /// <summary>
    /// Subclasses can override to change how byte sequences are written to disk.
    /// </summary>
    protected virtual ByteSequencesWriter GetWriter(Org.Apache.Lucene.Store.IndexOutput @out, long itemCount)
    {
        return new ByteSequencesWriter(@out);
    }

    /// <summary>
    /// Subclasses can override to change how byte sequences are read from disk.
    /// </summary>
    protected virtual Org.Apache.Lucene.Util.OfflineSorter.ByteSequencesReader GetReader(Org.Apache.Lucene.Store.ChecksumIndexInput @in, string name)
    {
        return new Org.Apache.Lucene.Util.OfflineSorter.ByteSequencesReader(@in, name);
    }

    /// <summary>
    /// Utility class to emit length-prefixed byte[] entries to an output stream for sorting.
    /// Complementary to {@link ByteSequencesReader}. You must use {@link CodecUtil#writeFooter} to
    /// write a footer at the end of the input file.
    /// </summary>
    public class ByteSequencesWriter : IDisposable
    {
        protected readonly Org.Apache.Lucene.Store.IndexOutput @out;
        // TODO: this should optimize the fixed width case as well
        /// <summary>
        /// Constructs a ByteSequencesWriter to the provided DataOutput
        /// </summary>
        public ByteSequencesWriter(Org.Apache.Lucene.Store.IndexOutput @out)
        {
            this.@out = @out;
        }

        /// <summary>
        /// Writes a BytesRef.
        /// </summary>
        /// <remarks>@see#write(byte[], int, int)</remarks>
        public void Write(BytesRef @ref)
        {
            if (!(@ref != null))
                Debug.Fail("@ref!=null");
            Write(@ref.bytes, @ref.offset, @ref.length);
        }

        /// <summary>
        /// Writes a byte array.
        /// </summary>
        /// <remarks>@see#write(byte[], int, int)</remarks>
        public void Write(byte[] bytes)
        {
            Write(bytes, 0, bytes.Length);
        }

        /// <summary>
        /// Writes a byte array.
        /// 
        /// <p>The length is written as a <code>short</code>, followed by the bytes.
        /// </summary>
        public virtual void Write(byte[] bytes, int off, int len)
        {
            if (!(bytes != null))
                Debug.Fail("bytes!=null");
            if (!(off >= 0 && off + len <= bytes.Length))
                Debug.Fail("off>=0&&off+len<=bytes.length");
            if (!(len >= 0))
                Debug.Fail("len>=0");
            if (len > short.MaxValue)
            {
                throw new ArgumentException("len must be <= " + short.MaxValue + "; got " + len);
            }

            @out.WriteShort((short)(len));
            @out.WriteBytes(bytes, off, len);
        }

        /// <summary>
        /// Closes the provided {@link IndexOutput}.
        /// </summary>
        public virtual void Dispose()
        {
            @out.Dispose();
        }
    }

    /// <summary>
    /// Utility class to read length-prefixed byte[] entries from an input. Complementary to {@link
    /// ByteSequencesWriter}.
    /// </summary>
    public class ByteSequencesReader : BytesRefIterator, IDisposable
    {
        protected readonly string name;
        protected readonly Org.Apache.Lucene.Store.ChecksumIndexInput @in;
        protected readonly long end;
        protected readonly BytesRefBuilder @ref = new BytesRefBuilder();
        /// <summary>
        /// Constructs a ByteSequencesReader from the provided IndexInput
        /// </summary>
        public ByteSequencesReader(Org.Apache.Lucene.Store.ChecksumIndexInput @in, string name)
        {
            this.@in = @in;
            this.name = name;
            end = @in.Length() - CodecUtil.FooterLength();
        }

        /// <summary>
        /// Reads the next entry into the provided {@link BytesRef}. The internal storage is resized if
        /// needed.
        /// </summary>
        /// <returns>Returns <code>false</code> if EOF occurred when trying to read the header of the next
        ///     sequence. Returns <code>true</code> otherwise.</returns>
        /// <exception cref = "EOFException">if the file ends before the full sequence is read.</exception>
        public virtual BytesRef Next()
        {
            if (@in.GetFilePointer() >= end)
            {
                return null;
            }

            short length = @in.ReadShort();
            @ref.GrowNoCopy(length);
            @ref.SetLength(length);
            @in.ReadBytes(@ref.Bytes(), 0, length);
            return @ref.Get();
        }

        /// <summary>
        /// Closes the provided {@link IndexInput}.
        /// </summary>
        public virtual void Dispose()
        {
            @in.Dispose();
        }
    }

    /// <summary>
    /// Returns the comparator in use to sort entries
    /// </summary>
    public virtual IComparer<BytesRef> GetComparator()
    {
        return comparator;
    }

    /// <summary>
    /// Sorts one in-memory partition, writes it to disk, and returns the resulting file-based
    /// partition.
    /// </summary>
    private class SortPartitionTask : Callable<Partition>
    {
        private readonly Org.Apache.Lucene.Store.Directory dir;
        private readonly Partition part;
        public SortPartitionTask(Org.Apache.Lucene.Store.Directory dir, Partition part)
        {
            this.dir = dir;
            this.part = part;
        }

        public virtual Partition Call()
        {
            try
            {
                using (Org.Apache.Lucene.Store.IndexOutput tempFile = dir.CreateTempOutput(this.pclass.tempFileNamePrefix, "sort", IOContext.DEFAULT))
                using (ByteSequencesWriter @out = GetWriter(tempFile, part.buffer.Count))
                {
                    BytesRef spare;
                    long startMS = System.CurrentTimeMillis();
                    BytesRefIterator iter = part.buffer.GetEnumerator(this.pclass.comparator);
                    this.pclass.sortInfo.sortTimeMS.AddAndGet(System.CurrentTimeMillis() - startMS);
                    int count = 0;
                    while ((spare = iter.Next()) != null)
                    {
                        @out.Write(spare);
                        count++;
                    }

                    if (!(count == part.count))
                        Debug.Fail("count==part.count");
                    CodecUtil.WriteFooter(@out.@out);
                    part.buffer.Clear();
                    return new Partition(tempFile.GetName(), part.count);
                }
            }
            finally
            {
                if (this.pclass.partitionsInRAM != null)
                {
                    this.pclass.partitionsInRAM.Release();
                }
            }
        }

        private readonly OfflineSorter pclass;
    }

    private Partition GetPartition(Future<Partition> future)
    {
        try
        {
            return future.Get();
        }
        catch (InterruptedException ie)
        {
            throw new ThreadInterruptedException(ie);
        }
        catch (ExecutionException ee)
        {
            // Theoretically cause can be null; guard against that.
            Exception cause = ee.GetCause();
            throw IOUtils.RethrowAlways(cause != null ? cause : ee);
        }
    }

    /// <summary>
    /// Merges multiple file-based partitions to a single on-disk partition.
    /// </summary>
    private class MergePartitionsTask : Callable<Partition>
    {
        private readonly Org.Apache.Lucene.Store.Directory dir;
        private readonly IList<Future<Partition>> segmentsToMerge;
        public MergePartitionsTask(Org.Apache.Lucene.Store.Directory dir, IList<Future<Partition>> segmentsToMerge)
        {
            this.dir = dir;
            this.segmentsToMerge = segmentsToMerge;
        }

        public virtual Partition Call()
        {
            long totalCount = 0;
            foreach (Future<Partition> segment in segmentsToMerge)
            {
                totalCount += this.pclass.GetPartition(segment).count;
            }

            PriorityQueue<FileAndTop> queue = new AnonymousPriorityQueue(segmentsToMerge.Count, this);
            Org.Apache.Lucene.Util.OfflineSorter.ByteSequencesReader[] streams = new Org.Apache.Lucene.Util.OfflineSorter.ByteSequencesReader[segmentsToMerge.Count];
            string newSegmentName = null;
            long startMS = System.CurrentTimeMillis();
            try
            {
                using (ByteSequencesWriter writer = this.pclass.GetWriter(dir.CreateTempOutput(this.pclass.tempFileNamePrefix, "sort", IOContext.DEFAULT), totalCount))
                {
                    newSegmentName = writer.@out.GetName();
                    // Open streams and read the top for each file
                    for (int i = 0; i < segmentsToMerge.Count; i++)
                    {
                        Partition segment = this.pclass.GetPartition(segmentsToMerge[i]);
                        streams[i] = this.pclass.GetReader(dir.OpenChecksumInput(segment.fileName), segment.fileName);
                        BytesRef item = null;
                        try
                        {
                            item = streams[i].Next();
                        }
                        catch (Exception t)
                        {
                            this.pclass.VerifyChecksum(t, streams[i]);
                        }

                        if (!(item != null))
                            Debug.Fail("item!=null");
                        queue.InsertWithOverflow(new FileAndTop(i, item));
                    }

                    // Unix utility sort() uses ordered array of files to pick the next line from, updating
                    // it as it reads new lines. The PQ used here is a more elegant solution and has
                    // a nicer theoretical complexity bound :) The entire sorting process is I/O bound anyway
                    // so it shouldn't make much of a difference (didn't check).
                    FileAndTop top;
                    while ((top = queue.Top()) != null)
                    {
                        writer.Write(top.current);
                        try
                        {
                            top.current = streams[top.fd].Next();
                        }
                        catch (Exception t)
                        {
                            this.pclass.VerifyChecksum(t, streams[top.fd]);
                        }

                        if (top.current != null)
                        {
                            queue.UpdateTop();
                        }
                        else
                        {
                            queue.Pop();
                        }
                    }

                    CodecUtil.WriteFooter(writer.@out);
                    foreach (Org.Apache.Lucene.Util.OfflineSorter.ByteSequencesReader reader in streams)
                    {
                        CodecUtil.CheckFooter(reader.@in);
                    }

                    this.pclass.sortInfo.mergeTimeMS.AddAndGet(System.CurrentTimeMillis() - startMS);
                }
            }
            finally
            {
                IOUtils.Dispose(streams);
            }

            IList<string> toDelete = new List();
            foreach (Future<Partition> segment in segmentsToMerge)
            {
                toDelete.Add(this.pclass.GetPartition(segment).fileName);
            }

            IOUtils.DeleteFiles(dir, toDelete);
            return new Partition(newSegmentName, totalCount);
        }

        private sealed class AnonymousPriorityQueue : PriorityQueue
        {
            protected bool LessThan(FileAndTop a, FileAndTop b)
            {
                return this.pclass.pclass.comparator.Compare(a.current, b.current) < 0;
            }

            private readonly object arg1;
            private readonly MergePartitionsTask pclass;
            public AnonymousPriorityQueue(object arg1, MergePartitionsTask pclass) : base(arg1)
            {
                this.pclass = pclass;
            }
        }

        private readonly OfflineSorter pclass;
        private readonly OfflineSorter pclass;
    }
}
