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

namespace Lucene.Store;
public class NRTCachingDirectory : FilterDirectory, Accountable
{
    private readonly AtomicBoolean closed = new AtomicBoolean(false);
    /// <summary>
    /// Current total size of files in the cache is maintained separately for faster access.
    /// </summary>
    private readonly AtomicInt64 cacheSize = new AtomicInt64();
    /// <summary>
    /// RAM-resident directory that updates {@link #cacheSize} when files are successfully closed.
    /// </summary>
    private readonly ByteBuffersDirectory cacheDirectory;
    private readonly long maxMergeSizeBytes;
    private readonly long maxCachedBytes;
    private static readonly bool VERBOSE = false;
    /// <summary>
    /// We will cache a newly created output if 1) it's a flush or a merge and the estimated size of
    /// the merged segment is {@code <  =  maxMergeSizeMB } , and 2 ) the  total  cached  bytes  is { @ code   <  =  / / / maxCachedMB }  
    /// </summary>
    public NRTCachingDirectory(Lucene.Store.Directory @delegate, double maxMergeSizeMB, double maxCachedMB) : base(@delegate)
    {
        maxMergeSizeBytes = (long)((maxMergeSizeMB * 1024 * 1024));
        maxCachedBytes = (long)((maxCachedMB * 1024 * 1024));
        cacheDirectory = new ByteBuffersDirectory(new SingleInstanceLockFactory(), () => new ByteBuffersDataOutput(), ((fileName, content) =>
        {
            // Defensive check to handle the case the file has been deleted before this lambda
            // is called when the IndexOutput is closed. Unsafe in the unlikely case the deletion
            // happens concurrently on another thread.
            if (IsCachedFile(fileName) == false)
            {
                return null;
            }

        cacheSize.AddAndGet(content.Count);
        return ByteBuffersDirectory.OUTPUT_AS_MANY_BUFFERS.Apply(fileName, content);
    }));
    private readonly long maxMergeSizeBytes;
    private readonly long maxCachedBytes;
    private static readonly bool VERBOSE = false;
    /// <summary>
    /// We will cache a newly created output if 1) it's a flush or a merge and the estimated size of
    /// the merged segment is {@code <  =  maxMergeSizeMB } , and 2 ) the  total  cached  bytes  is { @ code    <  =  / / / maxCachedMB }   
    /// </summary>
    public NRTCachingDirectory(Lucene.Store.Directory @delegate, double maxMergeSizeMB, double maxCachedMB) : base(@delegate)
    {
        maxMergeSizeBytes = (long)((maxMergeSizeMB * 1024 * 1024));
        maxCachedBytes = (long)((maxCachedMB * 1024 * 1024));
    }

    public override string ToString()
    {
        return "NRTCachingDirectory(" + @in + "; maxCacheMB=" + (maxCachedBytes / 1024.0 / 1024.0) + " maxMergeSizeMB=" + (maxMergeSizeBytes / 1024.0 / 1024.0) + ")";
    }

    public override string[] ListAll()
    {
        lock (this)
        {
            ISet<string> files = new TreeSet<string>();
            Collections.AddAll(files, cacheDirectory.ListAll());
            Collections.AddAll(files, @in.ListAll());
            return files.ToArray<String[]>();
        }
    }

    public override void DeleteFile(string name)
    {
        lock (this)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("nrtdir.deleteFile name=" + name);
            }

            if (cacheDirectory.FileExists(name))
            {
                long size = cacheDirectory.FileLength(name);
                cacheDirectory.DeleteFile(name);
                long newSize = cacheSize.AddAndGet(-size);
                if (!(newSize >= 0))
                    Trace.Fail("newSize>=0");
            }
            else
            {
                @in.DeleteFile(name);
            }
        }
    }

    public override long FileLength(string name)
    {
        lock (this)
        {
            if (cacheDirectory.FileExists(name))
            {
                return cacheDirectory.FileLength(name);
            }
            else
            {
                return @in.FileLength(name);
            }
        }
    }

    public virtual string[] ListCachedFiles()
    {
        try
        {
            return cacheDirectory.ListAll();
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(nameof(IOException), e);
        }
    }

    public override Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext context)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println("nrtdir.createOutput name=" + name);
        }

        if (DoCacheWrite(name, context))
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("  to cache");
            }

            return cacheDirectory.CreateOutput(name, context);
        }
        else
        {
            return @in.CreateOutput(name, context);
        }
    }

    public override void Sync(ICollection<string> fileNames)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println("nrtdir.sync files=" + fileNames);
        }

        foreach (string fileName in fileNames)
        {
            UnCache(fileName);
        }

        @in.Sync(fileNames);
    }

    public override void Rename(string source, string dest)
    {
        UnCache(source);
        if (cacheDirectory.FileExists(dest))
        {
            throw new ArgumentException("target file " + dest + " already exists");
        }

        @in.Rename(source, dest);
    }

    public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
    {
        lock (this)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("nrtdir.openInput name=" + name);
            }

            if (cacheDirectory.FileExists(name))
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  from cache");
                }

                return cacheDirectory.OpenInput(name, context);
            }
            else
            {
                return @in.OpenInput(name, context);
            }
        }
    }

    /// <summary>
    /// Close this directory, which flushes any cached files to the delegate and then closes the
    /// delegate.
    /// </summary>
    public override void Dispose()
    {
        // NOTE: technically we shouldn't have to do this, ie,
        // IndexWriter should have sync'd all files, but we do
        // it for defensive reasons... or in case the app is
        // doing something custom (creating outputs directly w/o
        // using IndexWriter):
        IOUtils.Dispose(WrapperUtils.Create(() =>
        {
            if (!closed.GetAndSet(true))
            {
                foreach (string fileName in cacheDirectory.ListAll())
                {
                    UnCache(fileName);
                }
            }
        }), cacheDirectory, @in);
    }

    /// <summary>
    /// Subclass can override this to customize logic; return true if this file should be written to
    /// the RAM-based cache first.
    /// </summary>
    protected virtual bool DoCacheWrite(string name, Lucene.Store.IOContext context)
    {
        long bytes = 0;
        if (context.mergeInfo != null)
        {
            bytes = context.mergeInfo.estimatedMergeBytes;
        }
        else if (context.flushInfo != null)
        {
            bytes = context.flushInfo.estimatedSegmentSize;
        }
        else
        {
            return false;
        }

        return (bytes <= maxMergeSizeBytes) && (bytes + cacheSize.Get()) <= maxCachedBytes;
    }

    public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println("nrtdir.createTempOutput prefix=" + prefix + " suffix=" + suffix);
        }

        // This is very ugly/messy/dangerous (can in some disastrous case maybe create too many temp
        // files), but I don't know of a cleaner way:
        HashSet<string> toDelete = new HashSet();
        Lucene.Store.Directory first;
        Lucene.Store.Directory second;
        if (DoCacheWrite(prefix, context))
        {
            first = cacheDirectory;
            second = @in;
        }
        else
        {
            first = @in;
            second = cacheDirectory;
        }

        Lucene.Store.IndexOutput @out = null;
        try
        {
            using (IDisposable _ = (() => IOUtils.DeleteFiles(first, toDelete)))
            {
                while (true)
                {
                    @out = first.CreateTempOutput(prefix, suffix, context);
                    string name = @out.GetName();
                    toDelete.Add(name);
                    if (SlowFileExists(second, name))
                    {
                        @out.Dispose();
                    }
                    else
                    {
                        toDelete.Remove(name);
                        break;
                    }
                }
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, @out);
            throw t;
        }

        return @out;
    }

    /// <summary>
    /// Returns true if the file exists (can be opened), false if it cannot be opened, and (unlike
    /// Java's File.exists) throws IOException if there's some unexpected error.
    /// </summary>
    internal static bool SlowFileExists(Lucene.Store.Directory dir, string fileName)
    {
        try
        {
            dir.FileLength(fileName);
            return true;
        }
        catch (System.IO.FileNotFoundException _)
        {
            return false;
        }
    }

    private bool IsCachedFile(string fileName)
    {
        lock (this)
        {
            return cacheDirectory.FileExists(fileName);
        }
    }

    private void UnCache(string fileName)
    {
        // Must sync here because other sync methods have
        // if (cache.fileNameExists(name)) { ... } else { ... }:
        lock (this)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("nrtdir.unCache name=" + fileName);
            }

            if (!cacheDirectory.FileExists(fileName))
            {
                // Another thread beat us...
                return;
            }

            if (!(SlowFileExists(@in, fileName) == false))
                Trace.Fail("fileName=" + fileName + " exists both in cache and in delegate");
            @in.CopyFrom(cacheDirectory, fileName, fileName, IOContext.DEFAULT);
            cacheSize.AddAndGet(-cacheDirectory.FileLength(fileName));
            cacheDirectory.DeleteFile(fileName);
        }
    }

    public virtual long RamBytesUsed()
    {
        return cacheSize.Get();
    }
}