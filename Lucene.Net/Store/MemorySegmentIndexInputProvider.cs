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
internal sealed class MemorySegmentIndexInputProvider : MMapDirectory.MMapIndexInputProvider<ConcurrentDictionary<string, RefCountedSharedArena>>
{
    private readonly Optional<NativeAccess> nativeAccess;
    private readonly int sharedArenaMaxPermits;
    internal MemorySegmentIndexInputProvider(int maxPermits)
    {
        this.nativeAccess = NativeAccess.GetImplementation();
        this.sharedArenaMaxPermits = CheckMaxPermits(maxPermits);
    }

    public IndexInput OpenInput(System.IO.DirectoryInfo path, Org.Apache.Lucene.Store.IOContext context, int chunkSizePower, bool preload, Optional<string> group, ConcurrentDictionary<string, RefCountedSharedArena> arenas)
    {
        string resourceDescription = "MemorySegmentIndexInput(path=\"" + path.ToString() + "\")";
        // Work around for JDK-8259028: we need to unwrap our test-only file system layers
        path = Unwrappable.UnwrapAll(path);
        bool success = false;
        bool confined = context == IOContext.READONCE;
        Arena arena = confined ? Arena.OfConfined() : GetSharedArena(group, arenas);
        try
        {
            using (var fc = FileChannel.Open(path, StandardOpenOption.READ))
            {
                long fileSize = fc.Count();
                IndexInput @in = MemorySegmentIndexInput.NewInstance(resourceDescription, arena, Map(arena, resourceDescription, fc, context.ReadAdvice(), chunkSizePower, preload, fileSize), fileSize, chunkSizePower, confined);
                success = true;
                return @in;
            }
        }
        finally
        {
            if (success == false)
            {
                arena.Dispose();
            }
        }
    }

    public long GetDefaultMaxChunkSize()
    {
        return Constants.JRE_IS_64BIT ? (1L << 34) : (1L << 28);
    }

    public bool SupportsMadvise()
    {
        return nativeAccess.IsPresent();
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
            else if (nativeAccess.Filter(((na) => segment.Address() % na.GetPageSize() == 0)).IsPresent())
            {
                nativeAccess.Get().Madvise(segment, readAdvice);
            }

            segments[segNr] = segment;
            startOffset += segSize;
        }

        return segments;
    }

    public ConcurrentDictionary<string, RefCountedSharedArena> Attachment()
    {
        return new ConcurrentDictionary();
    }

    private static int CheckMaxPermits(int maxPermits)
    {
        if (RefCountedSharedArena.ValidMaxPermits(maxPermits))
        {
            return maxPermits;
        }

        Logger.GetLogger(typeof(MemorySegmentIndexInputProvider).GetName()).Warning("Invalid value for sysprop " + MMapDirectory.SHARED_ARENA_MAX_PERMITS_SYSPROP + ", must be positive and <= 0x07FF. The default value will be used.");
        return RefCountedSharedArena.DEFAULT_MAX_PERMITS;
    }

    /// <summary>
    /// Gets an arena for the given group, potentially aggregating files from the same segment into a
    /// single ref counted shared arena. A ref counted shared arena, if created will be added to the
    /// given arenas map.
    /// </summary>
    private Arena GetSharedArena(Optional<string> group, ConcurrentDictionary<string, RefCountedSharedArena> arenas)
    {
        if (group.IsEmpty())
        {
            return Arena.OfShared();
        }

        string key = group.Get();
        var refCountedArena = arenas.ComputeIfAbsent(key, ((s) => new RefCountedSharedArena(s, (() => arenas.Remove(s)), sharedArenaMaxPermits)));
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
                    v = new RefCountedSharedArena(s, (() => arenas.Remove(s)), sharedArenaMaxPermits);
                    // guaranteed to succeed
                    v.Acquire();
                    return v;
                }
            }));
        }
    }
}
