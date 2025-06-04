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
public class ExtrasFS : FilterFileSystemProvider
{
    private static readonly string EXTRA_FILE_NAME = "extra0";
    internal readonly bool active;
    internal readonly bool createDirectory;
    /// <summary>
    /// Create a new instance, wrapping {@code delegate}.
    /// </summary>
    /// <param name = "active">{@code true} if we should create extra files</param>
    /// <param name = "createDirectory">{@code true} if we should create directories instead of files. Ignored
    ///     if {@code active} is {@code false}.</param>
    public ExtrasFS(FileSystem @delegate, bool active, bool createDirectory) : base("extras://", @delegate)
    {
        this.active = active;
        this.createDirectory = createDirectory;
    }

    public override void CreateDirectory(System.IO.FileSystemInfo dir, params FileAttribute<object>[] attrs)
    {
        base.CreateDirectory(dir, attrs);
        if (active)
        {
            // lets add a bogus file... if this fails, we don't care, its best effort.
            try
            {
                System.IO.FileSystemInfo target = dir.Resolve(EXTRA_FILE_NAME);
                if (createDirectory)
                {
                    base.CreateDirectory(target, new FileAttribute<object>[0]);
                }
                else
                {
                    Files.CreateFile(target);
                }
            }
            catch (Exception _)
            {
            }
        }
    }

    // TODO: would be great if we overrode attributes, so file size was always zero for
    // our fake files. But this is tricky because its hooked into several places.
    // Currently MDW has a hack so we don't break disk full tests.
    /// <summary>
    /// </summary>
    /// <returns>Return true if {@code fileName} is one of the extra files added by this class.</returns>
    public static bool IsExtra(string fileName)
    {
        return fileName.Equals(EXTRA_FILE_NAME);
    }
}