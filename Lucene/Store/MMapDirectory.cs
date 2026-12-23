using static Lucene.Index.IndexFileNames;
using Lucene.Index;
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
using System.Globalization;

namespace Lucene.Store;
public class MMapDirectory : FSDirectory
{
    /// <summary>
    /// Argument for {@link #setPreload(BiPredicate)} that configures all files to be preloaded upon
    /// opening them.
    /// </summary>
    public static readonly BiPredicate<string, Lucene.Store.IOContext> ALL_FILES = ((_, _) => true);
    /// <summary>
    /// Argument for {@link #setPreload(BiPredicate)} that configures no files to be preloaded upon
    /// opening them.
    /// </summary>
    public static readonly BiPredicate<string, Lucene.Store.IOContext> NO_FILES = ((_, _) => false);
    /// <summary>
    /// Argument for {@link #setPreload(BiPredicate)} that configures files to be preloaded when they
    /// are hinted to do so.
    /// </summary>
    public static readonly BiPredicate<string, Lucene.Store.IOContext> PRELOAD_HINT = ((_, c) => c.Hints().Contains(PreloadHint.INSTANCE));
    /// <summary>
    /// This sysprop allows to control the total maximum number of mmapped files that can be associated
    /// with a single shared {@link java.lang.foreign.Arena foreign Arena}. For example, to set the max
    /// number of permits to 256, pass the following on the command line pass {@code
    /// -Dlucene.store.MMapDirectory.sharedArenaMaxPermits=256}. Setting a value of 1
    /// associates one file to one shared arena.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static readonly string SHARED_ARENA_MAX_PERMITS_SYSPROP = "lucene.store.MMapDirectory.sharedArenaMaxPermits";
    /// <summary>
    /// Argument for {@link #setGroupingFunction(Function)} that configures no grouping.
    /// </summary>
    public static readonly Func<string, Optional<string>> NO_GROUPING = ((_) => Optional<string>.Empty());
    /// <summary>
    /// Argument for {@link #setGroupingFunction(Function)} that configures grouping by segment.
    /// </summary>
    public static readonly Func<string, Optional<string>> GROUP_BY_SEGMENT = ((filename) =>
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
    });
    /// <summary>
    /// Argument for {@link #setReadAdvice(BiFunction)} that configures the read advice based on the
    /// context type and hints.
    /// 
    /// <p>Specifically, the advice is determined by evaluating the following conditions in order:
    /// 
    /// <ol>
    ///   <li>If the context is either of {@link IOContext.Context#MERGE} or {@link
    ///       IOContext.Context#FLUSH}, then {@link ReadAdvice#SEQUENTIAL},
    ///   <li>If the context {@link IOContext#hints() hints} contains {@link DataAccessHint#RANDOM},
    ///       then {@link ReadAdvice#RANDOM},
    ///   <li>If the context {@link IOContext#hints() hints} contains {@link
    ///       DataAccessHint#SEQUENTIAL}, then {@link ReadAdvice#SEQUENTIAL},
    ///   <li>Otherwise, {@link Constants#DEFAULT_READADVICE} is returned.
    /// </ol>
    /// </summary>
    public static readonly Func<string, Lucene.Store.IOContext, Optional<ReadAdvice>> ADVISE_BY_CONTEXT = ((string _, Lucene.Store.IOContext context) =>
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
    });
    private Func<string, Lucene.Store.IOContext, Optional<ReadAdvice>> readAdvice = ((_, _) => Optional<ReadAdvice>.Empty());
    private BiPredicate<string, Lucene.Store.IOContext> preload = NO_FILES;
    /// <summary>
    /// Default max chunk size:
    /// 
    /// <ul>
    ///   <li>16 GiBytes for 64 bit JVMs
    ///   <li>256 MiBytes for 32 bit JVMs
    /// </ul>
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
    public MMapDirectory(System.IO.FileSystemInfo path, LockFactory lockFactory) : this(path, lockFactory, DEFAULT_MAX_CHUNK_SIZE)
    {
    }

    /// <summary>
    /// Create a new MMapDirectory for the named location and {@link FSLockFactory#getDefault()}. The
    /// directory is created at the named location if it does not yet exist.
    /// </summary>
    /// <param name = "path">the path of the directory</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public MMapDirectory(System.IO.FileSystemInfo path) : this(path, FSLockFactory.GetDefault())
    {
    }

    /// <summary>
    /// Create a new MMapDirectory for the named location and {@link FSLockFactory#getDefault()}. The
    /// directory is created at the named location if it does not yet exist.
    /// </summary>
    /// <param name = "path">the path of the directory</param>
    /// <param name = "maxChunkSize">maximum chunk size (for default see {@link #DEFAULT_MAX_CHUNK_SIZE}) used
    ///     for memory mapping.</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public MMapDirectory(System.IO.FileSystemInfo path, long maxChunkSize) : this(path, FSLockFactory.GetDefault(), maxChunkSize)
    {
    }

    /// <summary>
    /// Create a new MMapDirectory for the named location, specifying the maximum chunk size used for
    /// memory mapping. The directory is created at the named location if it does not yet exist.
    /// 
    /// <p>Especially on 32 bit platform, the address space can be very fragmented, so large index
    /// files cannot be mapped. Using a lower chunk size makes the directory implementation a little
    /// bit slower (as the correct chunk may be resolved on lots of seeks) but the chance is higher
    /// that mmap does not fail. On 64 bit Java platforms, this parameter should always be large (like
    /// 16 GiBytes), as the address space is big enough. If it is larger, fragmentation of address
    /// space increases, but number of file handles and mappings is lower for huge installations with
    /// many open indexes.
    /// 
    /// <p><b>Please note:</b> The chunk size is always rounded down to a power of 2.
    /// </summary>
    /// <param name = "path">the path of the directory</param>
    /// <param name = "lockFactory">the lock factory to use, or null for the default ({@link
    ///     NativeFSLockFactory});</param>
    /// <param name = "maxChunkSize">maximum chunk size (for default see {@link #DEFAULT_MAX_CHUNK_SIZE}) used
    ///     for memory mapping.</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public MMapDirectory(System.IO.FileSystemInfo path, LockFactory lockFactory, long maxChunkSize) : base(path, lockFactory)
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
    /// <param name = "preload">a {@link BiPredicate} whose first argument is the file name, and second argument
    ///     is the {@link IOContext} used to open the file</param>
    /// <remarks>
    /// @see#ALL_FILES
    /// @see#PRELOAD_HINT
    /// @see#NO_FILES
    /// </remarks>
    public virtual void SetPreload(BiPredicate<string, Lucene.Store.IOContext> preload)
    {
        this.preload = preload;
    }

    /// <summary>
    /// Configure {@link ReadAdvice} for certain files. The default implementation uses the {@link
    /// Constants#DEFAULT_READADVICE}.
    /// </summary>
    /// <param name = "toReadAdvice">a {@link Function} whose first argument is the file name, and second
    ///     argument is the {@link IOContext} used to open the file. Returns {@code
    ///     Optional.of(ReadAdvice)} to use a specific read advice, or {@code Optional.empty()} if a
    ///     default should be used</param>
    public virtual void SetReadAdvice(Func<string, Lucene.Store.IOContext, Optional<ReadAdvice>> toReadAdvice)
    {
        this.readAdvice = toReadAdvice;
    }

    /// <summary>
    /// Configures a grouping function for files that are part of the same logical group. The gathering
    /// of files into a logical group is a hint that allows for better handling of resources.
    /// 
    /// <p>By default, grouping is {@link #GROUP_BY_SEGMENT}. To disable, invoke this method with
    /// {@link #NO_GROUPING}.
    /// </summary>
    /// <param name = "groupingFunction">a function that accepts a file name and returns an optional group key.
    ///     If the optional is present, then its value is the logical group to which the file belongs.
    ///     Otherwise, the file name if not associated with any logical group.</param>
    public virtual void SetGroupingFunction(Func<string, Optional<string>> groupingFunction)
    {
        this.groupingFunction = groupingFunction;
    }

    /// <summary>
    /// Returns the current mmap chunk size.
    /// </summary>
    /// <remarks>@see#MMapDirectory(Path, LockFactory, long)</remarks>
    public long GetMaxChunkSize()
    {
        return 1L << chunkSizePower;
    }

    /// <summary>
    /// Creates an IndexInput for the file with the given name.
    /// </summary>
    public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
    {
        EnsureOpen();
        EnsureCanRead(name);
        System.IO.FileSystemInfo path = directory.Resolve(name);
        string resourceDescription = "MemorySegmentIndexInput(path=\"" + path.ToString() + "\")";
        bool confined = context.Hints().Contains(ReadOnceHint.INSTANCE);
        // the function this input is opened with, even if setReadAdvice is called later
        var readAdviceFunction = readAdvice;
        Func<Lucene.Store.IOContext, ReadAdvice> toReadAdvice = ((c) => readAdviceFunction(name, c).OrElse(Constants.DEFAULT_READADVICE));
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
        catch (Exception t)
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
        int nrSegments = (int)((length >>> chunkSizePower)) + 1;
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
            catch (System.IO.IOException ioe)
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
            else if (readAdvice != ReadAdvice.NORMAL && NATIVE_ACCESS.Filter(((na) => segment.Address() % na.GetPageSize() == 0)).IsPresent())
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
            return arenas.Compute(key, ((s, v) =>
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
            }));
        }
    }

    private static System.IO.IOException ConvertMapFailedIOException(System.IO.IOException ioe, string resourceDescription, long bufSize)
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

        System.IO.IOException newIoe = new System.IO.IOException(String.Format(Locale.ENGLISH, "{0}: {1} [this may be caused by lack of enough unfragmented virtual address space " + "or too restrictive virtual memory limits enforced by the operating system, " + "preventing us to map a chunk of {2} bytes. {3}More information: " + "https://blog.thetaphi.de/2012/07/use-lucenes-mmapdirectory-on-64bit.html]", originalMessage, resourceDescription, bufSize, moreInfo), originalCause);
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
            string str = DummySystem.GetProperty(SHARED_ARENA_MAX_PERMITS_SYSPROP);
            if (str != null)
            {
                ret = int.Parse(str, CultureInfo.InvariantCulture);
            }
        }
        catch (Exception e) when (e is FormatException or OverflowException)
        {
            Logger.GetLogger(typeof(MMapDirectory).GetName()).Warning("Cannot read sysprop " + SHARED_ARENA_MAX_PERMITS_SYSPROP + ", so the default value will be used.");
        }
        catch (SecurityException _)
        {
            Logger.GetLogger(typeof(MMapDirectory).GetName()).Warning("Cannot read sysprop " + SHARED_ARENA_MAX_PERMITS_SYSPROP + ", so the default value will be used.");
        }

        return ret;
    }

    /// <summary>
    /// Returns true, if MMapDirectory uses the platform's {@code madvise()} syscall to advise how OS
    /// kernel should handle paging after opening a file.
    /// </summary>
    public static bool SupportsMadvise()
    {
        return NATIVE_ACCESS.IsPresent();
    }
}
