using Lucene.Util;

namespace Lucene.Store;

/// <summary>
/// <para>
/// Wraps a RAM-resident directory around any provided delegate directory, to be used during NRT
/// search.
/// </para>
/// <para>
/// This class is likely only useful in a near-real-time context, where indexing rate is lowish
/// but reopen rate is highish, resulting in many tiny files being written. This directory keeps such
/// segments (as well as the segments produced by merging them, as long as they are small enough), in
/// RAM.
/// </para>
/// <para>
/// This is safe to use: when your app calls {IndexWriter#commit}, all cached files will be
/// flushed from the cached and sync'd.
/// </para>
/// <para>
/// Here's a simple example usage:
/// </para>
/// <code>
///   Directory fsDir = FSDirectory.open(new File("/path/to/index").toPath());
///   NRTCachingDirectory cachedFSDir = new NRTCachingDirectory(fsDir, 5.0, 60.0);
///   IndexWriterConfig conf = new IndexWriterConfig(analyzer);
///   IndexWriter writer = new IndexWriter(cachedFSDir, conf);
/// </code>
/// <para>
/// This will cache all newly flushed segments, all merges whose expected segment size is <c>&lt;= 5 MB</c>, unless the net cached bytes exceed 60 MB at which point all writes will not be cached
/// (until the net bytes fall below 60 MB).
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class NRTCachingDirectory : FilterDirectory, IAccountable
{
    private readonly AtomicBoolean closed = new AtomicBoolean(false);
    /// <summary>
    /// Current total size of files in the cache is maintained separately for faster access.
    /// </summary>
    private readonly AtomicInt64 cacheSize = new AtomicInt64();
    /// <summary>
    /// RAM-resident directory that updates <c>CacheSize</c> when files are successfully closed.
    /// </summary>
    private readonly ByteBuffersDirectory cacheDirectory;
    private readonly long maxMergeSizeBytes;
    private readonly long maxCachedBytes;
    private static readonly bool VERBOSE = false;
    /// <summary>
    /// We will cache a newly created output if 1) it's a flush or a merge and the estimated size of
    /// the merged segment is <c>&lt;= maxMergeSizeMB</c>, and 2) the total cached bytes is <c>&lt;= maxCachedMB</c>
    /// </summary>
    public NRTCachingDirectory(Directory @delegate, double maxMergeSizeMB, double maxCachedMB) : base(@delegate)
    {
        maxMergeSizeBytes = (long)(maxMergeSizeMB * 1024 * 1024);
        maxCachedBytes = (long)(maxCachedMB * 1024 * 1024);
        cacheDirectory = new ByteBuffersDirectory(new SingleInstanceLockFactory(), () => new ByteBuffersDataOutput(), (fileName, content) =>
        {
            // Defensive check to handle the case the file has been deleted before this lambda
            // is called when the IndexOutput is closed. Unsafe in the unlikely case the deletion
            // happens concurrently on another thread.
            if (IsCachedFile(fileName) == false)
            {
                return null;
            }

            cacheSize.AddAndGet(content.Size());
            return ByteBuffersDirectory.OUTPUT_AS_MANY_BUFFERS.Apply(fileName, content);
        });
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
            return files.ToArray();
        }
    }

    public override void DeleteFile(string name)
    {
        lock (this)
        {
            if (VERBOSE)
            {
                JavaSystem.Out.Println("nrtdir.deleteFile name=" + name);
            }

            if (cacheDirectory.FileExists(name))
            {
                long size = cacheDirectory.FileLength(name);
                cacheDirectory.DeleteFile(name);
                long newSize = cacheSize.AddAndGet(-size);
                if (Asserts.Enabled && !(newSize >= 0))
                    throw new InvalidOperationException("newSize>=0");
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
        catch (IOException e)
        {
            throw new IOException(nameof(IOException), e);
        }
    }

    public override IndexOutput CreateOutput(string name, IOContext context)
    {
        if (VERBOSE)
        {
            JavaSystem.Out.Println("nrtdir.createOutput name=" + name);
        }

        if (DoCacheWrite(name, context))
        {
            if (VERBOSE)
            {
                JavaSystem.Out.Println("  to cache");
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
            JavaSystem.Out.Println("nrtdir.sync files=" + JavaText.Format(fileNames));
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

    public override IndexInput OpenInput(string name, IOContext context)
    {
        lock (this)
        {
            if (VERBOSE)
            {
                JavaSystem.Out.Println("nrtdir.openInput name=" + name);
            }

            if (cacheDirectory.FileExists(name))
            {
                if (VERBOSE)
                {
                    JavaSystem.Out.Println("  from cache");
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
    protected virtual bool DoCacheWrite(string name, IOContext context)
    {
        long bytes = 0;
        if (context.MergeInfo() != null)
        {
            bytes = context.MergeInfo().estimatedMergeBytes;
        }
        else if (context.FlushInfo() != null)
        {
            bytes = context.FlushInfo().estimatedSegmentSize;
        }
        else
        {
            return false;
        }

        return (bytes <= maxMergeSizeBytes) && (bytes + cacheSize.Get()) <= maxCachedBytes;
    }

    public override IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context)
    {
        if (VERBOSE)
        {
            JavaSystem.Out.Println("nrtdir.createTempOutput prefix=" + prefix + " suffix=" + suffix);
        }

        // This is very ugly/messy/dangerous (can in some disastrous case maybe create too many temp
        // files), but I don't know of a cleaner way:
        HashSet<string> toDelete = new HashSet<string>();
        Directory first;
        Directory second;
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

        IndexOutput @out = null;
        try
        {
            using (IDisposable _ = WrapperUtils.Create(() => IOUtils.DeleteFiles(first, toDelete)))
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
            throw;
        }

        return @out;
    }

    /// <summary>
    /// Returns true if the file exists (can be opened), false if it cannot be opened, and (unlike
    /// Java's File.exists) throws IOException if there's some unexpected error.
    /// </summary>
    internal static bool SlowFileExists(Directory dir, string fileName)
    {
        try
        {
            dir.FileLength(fileName);
            return true;
        }
        catch (FileNotFoundException)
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
                JavaSystem.Out.Println("nrtdir.unCache name=" + fileName);
            }

            if (!cacheDirectory.FileExists(fileName))
            {
                // Another thread beat us...
                return;
            }

            if (Asserts.Enabled && !(SlowFileExists(@in, fileName) == false))
                throw new InvalidOperationException("fileName=" + fileName + " exists both in cache and in delegate");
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
