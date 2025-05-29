using static Org.Apache.Lucene.Index.IndexFileNames;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Store;
public class MMapDirectory : FSDirectory
{
    /// <summary>
    /// Argument for {@link #setPreload(BiPredicate)} that configures all files to be preloaded upon
    /// opening them.
    /// </summary>
    public static readonly BiPredicate<string, Org.Apache.Lucene.Store.IOContext> ALL_FILES = ((filename, context) => true);
    /// <summary>
    /// Argument for {@link #setPreload(BiPredicate)} that configures no files to be preloaded upon
    /// opening them.
    /// </summary>
    public static readonly BiPredicate<string, Org.Apache.Lucene.Store.IOContext> NO_FILES = ((filename, context) => false);
    /// <summary>
    /// This sysprop allows to control the total maximum number of mmapped files that can be associated
    /// with a single shared {@link java.lang.foreign.Arena foreign Arena}. For example, to set the max
    /// number of permits to 256, pass the following on the command line pass {@code
    /// -Dorg.apache.lucene.store.MMapDirectory.sharedArenaMaxPermits=256}. Setting a value of 1
    /// associates one file to one shared arena.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static readonly string SHARED_ARENA_MAX_PERMITS_SYSPROP = "org.apache.lucene.store.MMapDirectory.sharedArenaMaxPermits";
    /// <summary>
    /// Argument for {@link #setGroupingFunction(Function)} that configures no grouping.
    /// </summary>
    public static readonly Func<string, Optional<string>> NO_GROUPING = ((filename) => Optional.Empty());
    /// <summary>
    /// Argument for {@link #setGroupingFunction(Function)} that configures grouping by segment.
    /// </summary>
    public static readonly Func<string, Optional<string>> GROUP_BY_SEGMENT = ((filename) =>
    {
        if (!CODEC_FILE_PATTERN.Matcher(filename).Matches())
        {
            return Optional.Empty();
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
        catch (NumberFormatException unused)
        {
        }

        return Optional.Of(groupKey);
    });
    /// <summary>
    /// Argument for {@link #setPreload(BiPredicate)} that configures files to be preloaded upon
    /// opening them if they use the {@link ReadAdvice#RANDOM_PRELOAD} advice.
    /// </summary>
    public static readonly BiPredicate<string, Org.Apache.Lucene.Store.IOContext> BASED_ON_LOAD_IO_CONTEXT = ((filename, context) => context.ReadAdvice() == ReadAdvice.RANDOM_PRELOAD);
    private BiPredicate<string, Org.Apache.Lucene.Store.IOContext> preload = NO_FILES;
    /// <summary>
    /// Default max chunk size:
    /// 
    /// <ul>
    ///   <li>16 GiBytes for 64 bit JVMs
    ///   <li>256 MiBytes for 32 bit JVMs
    /// </ul>
    /// </summary>
    public static readonly long DEFAULT_MAX_CHUNK_SIZE;
    /// <summary>
    /// A provider specific context object or null, that will be passed to openInput.
    /// </summary>
    internal readonly object attachment = PROVIDER.Attachment();
    private Func<string, Optional<string>> groupingFunction = GROUP_BY_SEGMENT;
    internal readonly int chunkSizePower;
    /// <summary>
    /// Create a new MMapDirectory for the named location. The directory is created at the named
    /// location if it does not yet exist.
    /// </summary>
    /// <param name = "path">the path of the directory</param>
    /// <param name = "lockFactory">the lock factory to use</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public MMapDirectory(System.IO.DirectoryInfo path, LockFactory lockFactory) : this(path, lockFactory, DEFAULT_MAX_CHUNK_SIZE)
    {
    }

    /// <summary>
    /// Create a new MMapDirectory for the named location and {@link FSLockFactory#getDefault()}. The
    /// directory is created at the named location if it does not yet exist.
    /// </summary>
    /// <param name = "path">the path of the directory</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public MMapDirectory(System.IO.DirectoryInfo path) : this(path, FSLockFactory.GetDefault())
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
    public MMapDirectory(System.IO.DirectoryInfo path, long maxChunkSize) : this(path, FSLockFactory.GetDefault(), maxChunkSize)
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
    /// 1 GiBytes, or even larger with recent Java versions), as the address space is big enough. If it
    /// is larger, fragmentation of address space increases, but number of file handles and mappings is
    /// lower for huge installations with many open indexes.
    /// 
    /// <p><b>Please note:</b> The chunk size is always rounded down to a power of 2.
    /// </summary>
    /// <param name = "path">the path of the directory</param>
    /// <param name = "lockFactory">the lock factory to use, or null for the default ({@link
    ///     NativeFSLockFactory});</param>
    /// <param name = "maxChunkSize">maximum chunk size (for default see {@link #DEFAULT_MAX_CHUNK_SIZE}) used
    ///     for memory mapping.</param>
    /// <exception cref = "IOException">if there is a low-level I/O error</exception>
    public MMapDirectory(System.IO.DirectoryInfo path, LockFactory lockFactory, long maxChunkSize) : base(path, lockFactory)
    {
        if (maxChunkSize <= 0L)
        {
            throw new ArgumentException("Maximum chunk size for mmap must be >0");
        }

        this.chunkSizePower = (sizeof(long) * 8) - 1 - Long.NumberOfLeadingZeros(maxChunkSize);
        if (!((1L << chunkSizePower) <= maxChunkSize))
            Debug.Fail("(1L<<chunkSizePower)<=maxChunkSize");
        if (!((1L << chunkSizePower) > (maxChunkSize / 2)))
            Debug.Fail("(1L<<chunkSizePower)>(maxChunkSize/2)");
    }

    /// <summary>
    /// Configure which files to preload in physical memory upon opening. The default implementation
    /// does not preload anything. The behavior is best effort and operating system-dependent.
    /// </summary>
    /// <param name = "preload">a {@link BiPredicate} whose first argument is the file name, and second argument
    ///     is the {@link IOContext} used to open the file</param>
    /// <remarks>
    /// @see#ALL_FILES
    /// @see#NO_FILES
    /// </remarks>
    public virtual void SetPreload(BiPredicate<string, Org.Apache.Lucene.Store.IOContext> preload)
    {
        this.preload = preload;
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
    public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
    {
        EnsureOpen();
        EnsureCanRead(name);
        System.IO.DirectoryInfo path = directory.Resolve(name);
        return PROVIDER.OpenInput(path, context, chunkSizePower, preload.Test(name, context), groupingFunction.Apply(name), attachment);
    }

    // visible for tests:
    internal static readonly MMapIndexInputProvider<object> PROVIDER;
    public interface MMapIndexInputProvider<A>
    {
        IndexInput OpenInput(System.IO.DirectoryInfo path, Org.Apache.Lucene.Store.IOContext context, int chunkSizePower, bool preload, Optional<string> group, A attachment);
        long GetDefaultMaxChunkSize();
        bool SupportsMadvise();
        /// <summary>
        /// An optional attachment of the provider, that will be passed to openInput.
        /// </summary>
        A Attachment()
        {
            return null;
        }

        System.IO.IOException ConvertMapFailedIOException(System.IO.IOException ioe, string resourceDescription, long bufSize)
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

            System.IO.IOException newIoe = new System.IO.IOException(String.Format(Locale.ENGLISH, "%s: %s [this may be caused by lack of enough unfragmented virtual address space " + "or too restrictive virtual memory limits enforced by the operating system, " + "preventing us to map a chunk of %d bytes. %sMore information: " + "https://blog.thetaphi.de/2012/07/use-lucenes-mmapdirectory-on-64bit.html]", originalMessage, resourceDescription, bufSize, moreInfo), originalCause);
            newIoe.SetStackTrace(ioe.GetStackTrace());
            return newIoe;
        }
    }

    private static int GetSharedArenaMaxPermitsSysprop()
    {
        // default value
        int ret = 1024;
        try
        {
            string str = System.GetProperty(SHARED_ARENA_MAX_PERMITS_SYSPROP);
            if (str != null)
            {
                ret = int.Parse(str);
            }
        }
        catch (NumberFormatException ignored)
        {
            Logger.GetLogger(typeof(MMapDirectory).GetName()).Warning("Cannot read sysprop " + SHARED_ARENA_MAX_PERMITS_SYSPROP + ", so the default value will be used.");
        }
        catch (SecurityException ignored)
        {
            Logger.GetLogger(typeof(MMapDirectory).GetName()).Warning("Cannot read sysprop " + SHARED_ARENA_MAX_PERMITS_SYSPROP + ", so the default value will be used.");
        }

        return ret;
    }

    private static MMapIndexInputProvider<A> LookupProvider<A>()
    {
        var maxPermits = GetSharedArenaMaxPermitsSysprop();
        var lookup = MethodHandles.Lookup();
        try
        {
            var cls = lookup.FindClass("org.apache.lucene.store.MemorySegmentIndexInputProvider");
            // we use method handles, so we do not need to deal with setAccessible as we have private
            // access through the lookup:
            var constr = lookup.FindConstructor(cls, MethodType.MethodType(typeof(void), typeof(int)));
            try
            {
                return (MMapIndexInputProvider<A>)(constr.Invoke(maxPermits));
            }
            catch (Exception e)
            {
                throw e;
            }
            catch (Exception e)
            {
                throw e;
            }
            catch (Exception th)
            {
                throw new InvalidOperationException(th);
            }
        }
        catch (NoSuchMethodException e)
        {
            throw new LinkageError("MemorySegmentIndexInputProvider is missing correctly typed constructor", e);
        }
        catch (IllegalAccessException e)
        {
            throw new LinkageError("MemorySegmentIndexInputProvider is missing correctly typed constructor", e);
        }
        catch (ClassNotFoundException cnfe)
        {
            throw new LinkageError("MemorySegmentIndexInputProvider is missing in Lucene JAR file", cnfe);
        }
    }

    /// <summary>
    /// Returns true, if MMapDirectory uses the platform's {@code madvise()} syscall to advise how OS
    /// kernel should handle paging after opening a file.
    /// </summary>
    public static bool SupportsMadvise()
    {
        return PROVIDER.SupportsMadvise();
    }

    static MMapDirectory()
    {
        PROVIDER = LookupProvider();
        DEFAULT_MAX_CHUNK_SIZE = PROVIDER.GetDefaultMaxChunkSize();
    }
}