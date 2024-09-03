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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Store;
internal sealed class MemorySegmentIndexInputProvider : MMapDirectory.MMapIndexInputProvider
{
    private readonly Optional<NativeAccess> nativeAccess;
    internal MemorySegmentIndexInputProvider()
    {
        this.nativeAccess = NativeAccess.GetImplementation();
    }

    public IndexInput OpenInput(System.IO.DirectoryInfo path, Org.Apache.Lucene.Store.IOContext context, int chunkSizePower, bool preload)
    {
        string resourceDescription = "MemorySegmentIndexInput(path=\"" + path.ToString() + "\")";
        // Work around for JDK-8259028: we need to unwrap our test-only file system layers
        path = Unwrappable.UnwrapAll(path);
        bool success = false;
        bool confined = context == IOContext.READONCE;
        Arena arena = confined ? Arena.OfConfined() : Arena.OfShared();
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
        return Constants.JRE_IS_64BIT ? (1 << 34) : (1 << 28);
    }

    public bool SupportsMadvise()
    {
        return nativeAccess.IsPresent();
    }

    private MemorySegment[] Map(Arena arena, string resourceDescription, FileChannel fc, ReadAdvice readAdvice, int chunkSizePower, bool preload, long length)
    {
        if ((length >>> chunkSizePower) >= int.MaxValue)
            throw new ArgumentException("File too big for chunk size: " + resourceDescription);
        long chunkSize = 1 << chunkSizePower;
        // we always allocate one more segments, the last one may be a 0 byte one
        int nrSegments = (int)((length >>> chunkSizePower)) + 1;
        MemorySegment[] segments = new MemorySegment[nrSegments];
        long startOffset = 0;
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
}
