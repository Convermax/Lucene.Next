using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Tests.Mockfile;
public class VirusCheckingFS : FilterFileSystemProvider
{
    private volatile bool enabled = true;
    private readonly AtomicInt64 state;
    /// <summary>
    /// Create a new instance, wrapping {@code delegate}.
    /// </summary>
    public VirusCheckingFS(FileSystem @delegate, long salt) : base("viruschecking://", @delegate)
    {
        this.state = new AtomicInt64(salt);
    }

    public virtual void Enable()
    {
        enabled = true;
    }

    public virtual bool IsEnabled()
    {
        return enabled;
    }

    public virtual void Disable()
    {
        enabled = false;
    }

    public override void Delete(System.IO.DirectoryInfo path)
    {
        // Fake but deterministic and hopefully portable like-randomness:
        long hash = state.IncrementAndGet() * path.GetFileName().GetHashCode();
        if (enabled && Files.Exists(path) && path.GetFileName().ToString().Equals(IndexWriter.WRITE_LOCK_NAME) == false && (hash % 5) == 1)
        {
            if (LuceneTestCase.VERBOSE)
            {
                System.@out.Println("NOTE: VirusCheckingFS now refusing to delete " + path);
            }

            throw new UnauthorizedAccessException("VirusCheckingFS is randomly refusing to delete file \"" + path + "\"");
        }

        base.Delete(path);
    } // TODO: we could be more evil here, e.g. rename, createOutput, deleteIfExists
}