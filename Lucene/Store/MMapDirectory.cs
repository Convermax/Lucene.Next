using System.Collections.Concurrent;
using System.Globalization;
using Lucene.Index;
using Lucene.Util;
using static Lucene.Index.IndexFileNames;

namespace Lucene.Store;

/// <summary>
/// <para>
/// File-based <see cref="Directory"/> implementation that uses mmap for reading, and <see cref="Lucene.Store.FSDirectory.FSIndexOutput"/> for writing.
/// </para>
/// <para>
/// <b>NOTE</b>: memory mapping uses up a portion of the virtual memory address space in your
/// process equal to the size of the file being mapped. Before using this class, be sure your have
/// plenty of virtual address space, e.g. by using a 64 bit JRE, or a 32 bit JRE with indexes that
/// are guaranteed to fit within the address space. On 32 bit platforms also consult <c>MMapDirectory(FileSystemInfo, LockFactory, long)</c> if you have problems with mmap failing because of
/// fragmented address space. If you get an <see cref="IOException"/> about mapping failed, it is
/// recommended to reduce the chunk size, until it works.
/// </para>
/// <para>
/// This class supports preloading files into physical memory upon opening. This can help improve
/// performance of searches on a cold page cache at the expense of slowing down opening an index. See
/// <c>SetPreload(BiPredicate)</c> for more details.
/// </para>
/// <para>
/// This class supports grouping of files that are part of the same logical group. This is a hint
/// that allows for better handling of resources. For example, individual files that are part of the
/// same segment can be considered part of the same logical group. See <c>SetGroupingFunction(Func)</c> for more details.
/// </para>
/// <para>
/// This class will use the modern <c>java.lang.foreign.MemorySegment</c> API available since
/// Java 21 which allows to safely unmap previously mmapped files after closing the <see cref="IndexInput"/>s. For more information about the foreign memory API read documentation of the <c>java.lang.foreign</c> package.
/// </para>
/// <para>
/// On some platforms like Linux and macOS, this class will invoke the syscall <c>madvise()</c>
/// to advise how OS kernel should handle paging after opening a file. For this to work, Java code
/// must be able to call native code. If this is not allowed, a warning is logged. To enable native
/// access for Lucene in a modularized application, pass <c>--enable-native-access=org.apache.lucene.core</c> to the Java command line. If Lucene is running in
/// a classpath-based application, use <c>--enable-native-access=ALL-UNNAMED</c>.
/// </para>
/// <para>
/// <b>NOTE:</b> Accessing this class either directly or indirectly from a thread while it's
/// interrupted can close the underlying channel immediately if at the same time the thread is
/// blocked on IO. The channel will remain closed and subsequent access to <see cref="MMapDirectory"/> will
/// throw a <c>ClosedChannelException</c>. If your application uses either <c>ThreadWrapper.Interrupt()</c> or <c>Future.Cancel(bool)</c> you should use the legacy <c>RAFDirectory</c> from the Lucene <c>misc</c> module in favor of <see cref="MMapDirectory"/>.
/// </para>
/// <para>
/// <b>NOTE:</b> If your application requires external synchronization, you should <b>not</b>
/// synchronize on the <c>MMapDirectory</c> instance as this may cause deadlock; use your own
/// (non-Lucene) objects instead.
/// </para>
/// </summary>
/// <seealso href="https://blog.thetaphi.de/2012/07/use-lucenes-mmapdirectory-on-64bit.html">Blog post
///     about MMapDirectory</seealso>
public class MMapDirectory : FSDirectory
{
    /// <summary>
    /// Argument for <see cref="SetPreload(BiPredicate{string, IOContext})"/> that configures all files to be preloaded upon
    /// opening them.
    /// </summary>
    public static readonly BiPredicate<string, IOContext> ALL_FILES = (_, _) => true;
    /// <summary>
    /// Argument for <see cref="SetPreload(BiPredicate{string, IOContext})"/> that configures no files to be preloaded upon
    /// opening them.
    /// </summary>
    public static readonly BiPredicate<string, IOContext> NO_FILES = (_, _) => false;
    /// <summary>
    /// Argument for <see cref="SetPreload(BiPredicate{string, IOContext})"/> that configures files to be preloaded when they
    /// are hinted to do so.
    /// </summary>
    public static readonly BiPredicate<string, IOContext> PRELOAD_HINT = (_, c) => c.Hints().Contains(PreloadHint.INSTANCE);
    /// <summary>
    /// This sysprop allows to control the total maximum number of mmapped files that can be associated
    /// with a single shared foreign Arena. For example, to set the max
    /// number of permits to 256, pass the following on the command line pass <c>-Dlucene.store.MMapDirectory.sharedArenaMaxPermits=256</c>. Setting a value of 1
    /// associates one file to one shared arena.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static readonly string SHARED_ARENA_MAX_PERMITS_SYSPROP = "lucene.store.MMapDirectory.sharedArenaMaxPermits";
    /// <summary>
    /// Argument for <see cref="SetGroupingFunction(Func{string, Optional{string}})"/> that configures no grouping.
    /// </summary>
    public static readonly Func<string, Optional<string>> NO_GROUPING = (_) => Optional<string>.Empty();
    /// <summary>
    /// Argument for <see cref="SetGroupingFunction(Func{string, Optional{string}})"/> that configures grouping by segment.
    /// </summary>
    public static readonly Func<string, Optional<string>> GROUP_BY_SEGMENT = (filename) =>
    {
        if (!CODEC_FILE_PATTERN.Matcher(filename).Matches())
        {
            return Optional<string>.Empty();
        }

        string groupKey = IndexFileNames.ParseSegmentName(filename).Substring(1);
        try
        {
            // keep the original generation (=0) in base group, later generations in extra group
            if (IndexFileNames.ParseGeneration(filename) > 0)
            {
                groupKey += "-g";
            }
        }
        catch (Exception e) when (e is FormatException or OverflowException)
        {
        }

        return Optional<string>.Of(groupKey);
    };
    /// <summary>
    /// <para>
    /// Argument for <see cref="SetReadAdvice(Func{string, IOContext, Optional{ReadAdvice}})"/> that configures the read advice based on the
    /// context type and hints.
    /// </para>
    /// <para>
    /// Specifically, the advice is determined by evaluating the following conditions in order:
    /// </para>
    /// <list type="number">
    /// <item><description>If the context is either of <see cref="Lucene.Store.IOContext.Context.MERGE"/> or <see cref="Lucene.Store.IOContext.Context.FLUSH"/>, then <see cref="ReadAdvice.SEQUENTIAL"/>,</description></item>
    /// <item><description>If the context hints contains <see cref="DataAccessHint.RANDOM"/>,
    ///       then <see cref="ReadAdvice.RANDOM"/>,</description></item>
    /// <item><description>If the context hints contains <see cref="DataAccessHint.SEQUENTIAL"/>, then <see cref="ReadAdvice.SEQUENTIAL"/>,</description></item>
    /// <item><description>Otherwise, <c>Constants.DEFAULT_READADVICE</c> is returned.</description></item>
    /// </list>
    /// </summary>
    public static readonly Func<string, IOContext, Optional<ReadAdvice>> ADVISE_BY_CONTEXT = (string _, IOContext context) =>
    {
        if (context.DoContext() == IOContext.Context.MERGE || context.DoContext() == IOContext.Context.FLUSH)
        {
            return Optional<ReadAdvice>.Of(ReadAdvice.SEQUENTIAL);
        }

        if (context.Hints().Contains(DataAccessHint.RANDOM))
        {
            return Optional<ReadAdvice>.Of(ReadAdvice.RANDOM);
        }

        if (context.Hints().Contains(DataAccessHint.SEQUENTIAL))
        {
            return Optional<ReadAdvice>.Of(ReadAdvice.SEQUENTIAL);
        }

        return Optional<ReadAdvice>.Of(Constants.DEFAULT_READADVICE);
    };
    private Func<string, IOContext, Optional<ReadAdvice>> readAdvice = (_, _) => Optional<ReadAdvice>.Empty();
    private BiPredicate<string, IOContext> preload = NO_FILES;
    /// <summary>
    /// Default max chunk size:
    ///
    /// <list type="bullet">
    /// <item><description>16 GiBytes for 64 bit JVMs</description></item>
    /// <item><description>256 MiBytes for 32 bit JVMs</description></item>
    /// </list>
    /// </summary>
    public static readonly long DEFAULT_MAX_CHUNK_SIZE = Constants.JRE_IS_64BIT ? (1L << 34) : (1L << 28);
    private static readonly Optional<NativeAccess> NATIVE_ACCESS = NativeAccess.GetImplementation();
    private static readonly int SHARED_ARENA_PERMITS = CheckMaxPermits(GetSharedArenaMaxPermitsSysprop());
    private Func<string, Optional<string>> groupingFunction = GROUP_BY_SEGMENT;
    internal readonly int chunkSizePower;
    internal readonly ConcurrentDictionary<string, RefCountedSharedArena> arenas = new ConcurrentDictionary<string, RefCountedSharedArena>();
    /// <summary>
    /// Create a new MMapDirectory for the named location. The directory is created at the named
    /// location if it does not yet exist.
    /// </summary>
    /// <param name = "path">the path of the directory</param>
    /// <param name = "lockFactory">the lock factory to use</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public MMapDirectory(FileSystemInfo path, LockFactory lockFactory) : this(path, lockFactory, DEFAULT_MAX_CHUNK_SIZE)
    {
    }

    /// <summary>
    /// Create a new MMapDirectory for the named location and <see cref="FSLockFactory.GetDefault()"/>. The
    /// directory is created at the named location if it does not yet exist.
    /// </summary>
    /// <param name="path">the path of the directory</param>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public MMapDirectory(FileSystemInfo path) : this(path, FSLockFactory.GetDefault())
    {
    }

    /// <summary>
    /// Create a new MMapDirectory for the named location and <see cref="FSLockFactory.GetDefault()"/>. The
    /// directory is created at the named location if it does not yet exist.
    /// </summary>
    /// <param name="path">the path of the directory</param>
    /// <param name="maxChunkSize">maximum chunk size (for default see <see cref="DEFAULT_MAX_CHUNK_SIZE"/>) used
    ///     for memory mapping.</param>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public MMapDirectory(FileSystemInfo path, long maxChunkSize) : this(path, FSLockFactory.GetDefault(), maxChunkSize)
    {
    }

    /// <summary>
    /// <para>
    /// Create a new MMapDirectory for the named location, specifying the maximum chunk size used for
    /// memory mapping. The directory is created at the named location if it does not yet exist.
    /// </para>
    /// <para>
    /// Especially on 32 bit platform, the address space can be very fragmented, so large index
    /// files cannot be mapped. Using a lower chunk size makes the directory implementation a little
    /// bit slower (as the correct chunk may be resolved on lots of seeks) but the chance is higher
    /// that mmap does not fail. On 64 bit Java platforms, this parameter should always be large (like
    /// 16 GiBytes), as the address space is big enough. If it is larger, fragmentation of address
    /// space increases, but number of file handles and mappings is lower for huge installations with
    /// many open indexes.
    /// </para>
    /// <para>
    /// <b>Please note:</b> The chunk size is always rounded down to a power of 2.
    /// </para>
    /// </summary>
    /// <param name="path">the path of the directory</param>
    /// <param name="lockFactory">the lock factory to use, or null for the default (<see cref="NativeFSLockFactory"/>);</param>
    /// <param name="maxChunkSize">maximum chunk size (for default see <see cref="DEFAULT_MAX_CHUNK_SIZE"/>) used
    ///     for memory mapping.</param>
    /// <exception cref="IOException">if there is a low-level I/O error</exception>
    public MMapDirectory(FileSystemInfo path, LockFactory lockFactory, long maxChunkSize) : base(path, lockFactory)
    {
        if (maxChunkSize <= 0L)
        {
            throw new ArgumentException("Maximum chunk size for mmap must be >0");
        }

        this.chunkSizePower = (sizeof(long) * 8) - 1 - LongUtils.NumberOfLeadingZeros(maxChunkSize);
        if (Asserts.Enabled && !((1L << chunkSizePower) <= maxChunkSize))
            throw new InvalidOperationException("(1L<<chunkSizePower)<=maxChunkSize");
        if (Asserts.Enabled && !((1L << chunkSizePower) > (maxChunkSize / 2)))
            throw new InvalidOperationException("(1L<<chunkSizePower)>(maxChunkSize/2)");
    }

    /// <summary>
    /// Configure which files to preload in physical memory upon opening. The default implementation
    /// does not preload anything. The behavior is best effort and operating system-dependent.
    /// </summary>
    /// <param name="preload">a <see cref="BiPredicate{T1, T2}"/> whose first argument is the file name, and second argument
    ///     is the <see cref="IOContext"/> used to open the file</param>
    /// <seealso cref="ALL_FILES"/>
    /// <seealso cref="PRELOAD_HINT"/>
    /// <seealso cref="NO_FILES"/>
    public virtual void SetPreload(BiPredicate<string, IOContext> preload)
    {
        this.preload = preload;
    }

    /// <summary>
    /// Configure <see cref="ReadAdvice"/> for certain files. The default implementation uses the <c>Constants.DEFAULT_READADVICE</c>.
    /// </summary>
    /// <param name="toReadAdvice">a <see cref="Func{TResult}"/> whose first argument is the file name, and second
    ///     argument is the <see cref="IOContext"/> used to open the file. Returns <c>Optional.of(ReadAdvice)</c> to use a specific read advice, or <c>Optional.empty()</c> if a
    ///     default should be used</param>
    public virtual void SetReadAdvice(Func<string, IOContext, Optional<ReadAdvice>> toReadAdvice)
    {
        this.readAdvice = toReadAdvice;
    }

    /// <summary>
    /// <para>
    /// Configures a grouping function for files that are part of the same logical group. The gathering
    /// of files into a logical group is a hint that allows for better handling of resources.
    /// </para>
    /// <para>
    /// By default, grouping is <see cref="GROUP_BY_SEGMENT"/>. To disable, invoke this method with
    /// <see cref="NO_GROUPING"/>.
    /// </para>
    /// </summary>
    /// <param name="groupingFunction">a function that accepts a file name and returns an optional group key.
    ///     If the optional is present, then its value is the logical group to which the file belongs.
    ///     Otherwise, the file name if not associated with any logical group.</param>
    public virtual void SetGroupingFunction(Func<string, Optional<string>> groupingFunction)
    {
        this.groupingFunction = groupingFunction;
    }

    /// <summary>
    /// Returns the current mmap chunk size.
    /// </summary>
    /// <seealso cref="MMapDirectory(FileSystemInfo, LockFactory, long)"/>
    public long GetMaxChunkSize()
    {
        return 1L << chunkSizePower;
    }

    /// <summary>
    /// Creates an IndexInput for the file with the given name.
    /// </summary>
    public override IndexInput OpenInput(string name, IOContext context)
    {
        EnsureOpen();
        EnsureCanRead(name);
        FileSystemInfo path = directory.Resolve(name);
        string resourceDescription = "MemorySegmentIndexInput(path=\"" + path.ToString() + "\")";
        bool confined = context.Hints().Contains(ReadOnceHint.INSTANCE);
        // the function this input is opened with, even if setReadAdvice is called later
        var readAdviceFunction = readAdvice;
        Func<IOContext, ReadAdvice> toReadAdvice = (c) => readAdviceFunction(name, c).OrElse(Constants.DEFAULT_READADVICE);
        Arena arena = confined ? Arena.OfConfined() : GetSharedArena(name, arenas);
        try
        {
            using (var fc = FileChannel.Open(path, OpenOption.READ))
            {
                long fileSize = fc.Count();
                ReadAdvice advice = toReadAdvice(context);
                bool preloaded = preload(name, context);
                // preloaded or within a page, any advice reads the same
                bool withinAPage = NATIVE_ACCESS.Filter(na => fileSize < na.GetPageSize()).IsPresent();
                return MemorySegmentIndexInput.NewInstance(resourceDescription, arena, Map(arena, resourceDescription, fc, advice, chunkSizePower, preloaded, fileSize), fileSize, chunkSizePower, confined, toReadAdvice, preloaded || withinAPage ? null : advice);
            }
        }
        catch (Exception)
        {
            arena.Dispose();
            throw;
        }
    }

    private MemorySegment[] Map(Arena arena, string resourceDescription, FileChannel fc, ReadAdvice readAdvice, int chunkSizePower, bool preload, long length)
    {
        if ((length >>> chunkSizePower) >= int.MaxValue)
            throw new ArgumentException("File too big for chunk size: " + resourceDescription);
        long chunkSize = 1L << chunkSizePower;
        // we always allocate one more segments, the last one may be a 0 byte one
        int nrSegments = (int)(length >>> chunkSizePower) + 1;
        MemorySegment[] segments = new MemorySegment[nrSegments];
        long startOffset = 0L;
        for (int segNr = 0; segNr < nrSegments; segNr++)
        {
            long segSize = (length > (startOffset + chunkSize)) ? chunkSize : (length - startOffset);
            MemorySegment segment;
            try
            {
                segment = fc.Map(MapMode.READ_ONLY, startOffset, segSize, arena);
            }
            catch (IOException ioe)
            {
                throw ConvertMapFailedIOException(ioe, resourceDescription, segSize);
            }

            // if preload apply it without madvise.
            // skip madvise if the address of our segment is not page-aligned (small segments due to
            // internal FileChannel logic)
            if (preload)
            {
                segment.Load();
            }
            else if (readAdvice != ReadAdvice.NORMAL && NATIVE_ACCESS.Filter((na) => segment.Address() % na.GetPageSize() == 0).IsPresent())
            {
                // No need to madvise with ReadAdvice.NORMAL since it is the OS' default read advice.
                NATIVE_ACCESS.Get().Madvise(segment, readAdvice);
            }

            segments[segNr] = segment;
            startOffset += segSize;
        }

        return segments;
    }

    /// <summary>
    /// Gets an arena for the given filename, potentially aggregating files from the same segment into
    /// a single ref counted shared arena. A ref counted shared arena, if created will be added to the
    /// given arenas map.
    /// </summary>
    private Arena GetSharedArena(string name, ConcurrentDictionary<string, RefCountedSharedArena> arenas)
    {
        var group = groupingFunction.Apply(name);
        if (group.IsEmpty())
        {
            return Arena.OfShared();
        }

        string key = group.Get();
        var refCountedArena = arenas.ComputeIfAbsent(key, s => new RefCountedSharedArena(s, a => arenas.TryRemove(KeyValuePair.Create(s, a)), SHARED_ARENA_PERMITS));
        if (refCountedArena.Acquire())
        {
            return refCountedArena;
        }
        else
        {
            return arenas.Compute(key, (s, v) =>
            {
                if (v != null && v.Acquire())
                {
                    return v;
                }
                else
                {
                    v = new RefCountedSharedArena(s, a => arenas.TryRemove(KeyValuePair.Create(s, a)), SHARED_ARENA_PERMITS);
                    // guaranteed to succeed
                    v.Acquire();
                    return v;
                }
            });
        }
    }

    private static IOException ConvertMapFailedIOException(IOException ioe, string resourceDescription, long bufSize)
    {
        string originalMessage;
        Exception originalCause;
        if (ioe.GetCause() is OutOfMemoryException)
        {
            // nested OOM confuses users, because it's "incorrect", just print a plain message:
            originalMessage = "Map failed";
            originalCause = null;
        }
        else
        {
            originalMessage = ioe.GetMessage();
            originalCause = ioe.GetCause();
        }

        string moreInfo;
        if (!Constants.JRE_IS_64BIT)
        {
            moreInfo = "MMapDirectory should only be used on 64bit platforms, because the address space on 32bit operating systems is too small. ";
        }
        else if (Constants.WINDOWS)
        {
            moreInfo = "Windows is unfortunately very limited on virtual address space. If your index size is several hundred Gigabytes, consider changing to Linux. ";
        }
        else if (Constants.LINUX)
        {
            moreInfo = "Please review 'ulimit -v', 'ulimit -m' (both should return 'unlimited'), and 'sysctl vm.max_map_count'. ";
        }
        else
        {
            moreInfo = "Please review 'ulimit -v', 'ulimit -m' (both should return 'unlimited'). ";
        }

        IOException newIoe = new IOException(String.Format(Locale.ENGLISH, "{0}: {1} [this may be caused by lack of enough unfragmented virtual address space " + "or too restrictive virtual memory limits enforced by the operating system, " + "preventing us to map a chunk of {2} bytes. {3}More information: " + "https://blog.thetaphi.de/2012/07/use-lucenes-mmapdirectory-on-64bit.html]", originalMessage, resourceDescription, bufSize, moreInfo), originalCause);
        //newIoe.SetStackTrace(ioe.GetStackTrace());
        return newIoe;
    }

    private static int CheckMaxPermits(int maxPermits)
    {
        if (RefCountedSharedArena.ValidMaxPermits(maxPermits))
        {
            return maxPermits;
        }

        Logger.GetLogger(typeof(MMapDirectory).GetName()).Warning("Invalid value for sysprop " + MMapDirectory.SHARED_ARENA_MAX_PERMITS_SYSPROP + ", must be positive and <= 0x07FF. The default value will be used.");
        return RefCountedSharedArena.DEFAULT_MAX_PERMITS;
    }

    private static int GetSharedArenaMaxPermitsSysprop()
    {
        int ret = RefCountedSharedArena.DEFAULT_MAX_PERMITS;
        try
        {
            string str = JavaSystem.GetProperty(SHARED_ARENA_MAX_PERMITS_SYSPROP);
            if (str != null)
            {
                ret = int.Parse(str, CultureInfo.InvariantCulture);
            }
        }
        catch (Exception e) when (e is FormatException or OverflowException)
        {
            Logger.GetLogger(typeof(MMapDirectory).GetName()).Warning("Cannot read sysprop " + SHARED_ARENA_MAX_PERMITS_SYSPROP + ", so the default value will be used.");
        }
        catch (SecurityException)
        {
            Logger.GetLogger(typeof(MMapDirectory).GetName()).Warning("Cannot read sysprop " + SHARED_ARENA_MAX_PERMITS_SYSPROP + ", so the default value will be used.");
        }

        return ret;
    }

    /// <summary>
    /// Returns true, if MMapDirectory uses the platform's <c>madvise()</c> syscall to advise how OS
    /// kernel should handle paging after opening a file.
    /// </summary>
    public static bool SupportsMadvise()
    {
        return NATIVE_ACCESS.IsPresent();
    }
}
