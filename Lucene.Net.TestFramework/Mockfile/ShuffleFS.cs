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
    internal readonly long seed;
    /// <summary>
    /// Create a new instance, wrapping {@code delegate}.
    /// </summary>
    public ShuffleFS(FileSystem @delegate, long seed) : base("shuffle://", @delegate)
    {
        this.seed = seed;
    }

    public override DirectoryStream<System.IO.DirectoryInfo> NewDirectoryStream(System.IO.DirectoryInfo dir, Filter<System.IO.DirectoryInfo> filter)
    {
        using (DirectoryStream<System.IO.DirectoryInfo> stream = base.NewDirectoryStream(dir, filter))
        {
            // read complete directory listing
            IList<System.IO.DirectoryInfo> contents = new List<System.IO.DirectoryInfo>();
            foreach (System.IO.DirectoryInfo path in stream)
            {
                contents.Add(path);
            }

            // sort first based only on filename
            Collections.Sort(contents,WrapperUtils.Create<DirectoryInfo>((path1, path2) => path1.GetFileName().ToString().CompareTo(path2.GetFileName().ToString())));
            // sort based on current class seed
            Collections.Shuffle(contents, new Random(seed));
            return new AnonymousDirectoryStream(contents);
        }
    }

    private sealed class AnonymousDirectoryStream : DirectoryStream
    {
        public IEnumerator<System.IO.DirectoryInfo> GetEnumerator()
        {
            return contents.GetEnumerator();
        }

        public void Dispose()
        {
        }

        private readonly // read complete directory listing
        IList<System.IO.DirectoryInfo> contents;
        public AnonymousDirectoryStream(// read complete directory listing
        IList<System.IO.DirectoryInfo> contents)
        {
            this.contents = contents;
        }
    }
}