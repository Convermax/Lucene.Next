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

namespace Lucene.Tests.Mockfile;
public class ShuffleFS : FilterFileSystemProvider
{
    internal readonly int seed;
    /// <summary>
    /// Create a new instance, wrapping {@code delegate}.
    /// </summary>
    public ShuffleFS(FileSystem @delegate, int seed) : base("shuffle://", @delegate)
    {
        this.seed = seed;
    }

    public override DirectoryStream<System.IO.FileSystemInfo> NewDirectoryStream(System.IO.FileSystemInfo dir, Filter<System.IO.FileSystemInfo> filter)
    {
        using (DirectoryStream<System.IO.FileSystemInfo> stream = base.NewDirectoryStream(dir, filter))
        {
            // read complete directory listing
            IList<System.IO.FileSystemInfo> contents = new List<System.IO.FileSystemInfo>();
            foreach (System.IO.FileSystemInfo path in stream)
            {
                contents.Add(path);
            }

            // sort first based only on filename
            Collections.Sort(contents,WrapperUtils.Create<FileSystemInfo>((path1, path2) => string.CompareOrdinal(path1.GetFileName().ToString(), path2.GetFileName().ToString())));
            // sort based on current class seed
            Collections.Shuffle(contents, new Random(seed));
            return new AnonymousDirectoryStream(contents);
        }
    }

    private sealed class AnonymousDirectoryStream : DirectoryStream<System.IO.FileSystemInfo>
    {
        public override IEnumerator<System.IO.FileSystemInfo> GetEnumerator()
        {
            return contents.GetEnumerator();
        }

        public override void Dispose()
        {
        }

        private readonly // read complete directory listing
        IList<System.IO.FileSystemInfo> contents;
        public AnonymousDirectoryStream(// read complete directory listing
        IList<System.IO.FileSystemInfo> contents)
        {
            this.contents = contents;
        }
    }
}