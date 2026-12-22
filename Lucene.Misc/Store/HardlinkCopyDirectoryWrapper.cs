using Lucene.Store;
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

namespace Lucene.Misc.Store;
public sealed class HardlinkCopyDirectoryWrapper : FilterDirectory
{
    /// <summary>
    /// Creates a new HardlinkCopyDirectoryWrapper delegating to the given directory
    /// </summary>
    public HardlinkCopyDirectoryWrapper(Lucene.Store.Directory @in) : base(@in)
    {
    }

    public override void CopyFrom(Lucene.Store.Directory from, string srcFile, string destFile, Lucene.Store.IOContext context)
    {
        Lucene.Store.Directory fromUnwrapped = FilterDirectory.Unwrap(from);
        Lucene.Store.Directory toUnwrapped = FilterDirectory.Unwrap(this);
        // try to unwrap to FSDirectory - we might be able to just create hard-links of these files and
        // save copying
        // the entire file.
        Exception suppressedException = null;
        bool tryCopy = true;
        if (fromUnwrapped is FSDirectory fromFsDir && toUnwrapped is FSDirectory toFsDir)
        {
            System.IO.FileSystemInfo fromPath = fromFsDir.GetDirectory();
            System.IO.FileSystemInfo toPath = toFsDir.GetDirectory();
            if (Files.Exists(fromPath.Resolve(srcFile)) && Files.Exists(toPath))
            {
                // only try hardlinks if we have permission to access the files
                // if not super.copyFrom() will give us the right exceptions
                try
                {
                    Files.CreateHardLink(toPath.Resolve(destFile), fromPath.Resolve(srcFile));
                }
                catch (DirectoryNotFoundException ex)
                {
                    suppressedException = ex; // in these cases we bubble up since it's a true error condition.
                }
                catch (System.IO.FileNotFoundException ex)
                {
                    suppressedException = ex; // in these cases we bubble up since it's a true error condition.
                }
                catch (FileAlreadyExistsException ex)
                {
                    suppressedException = ex; // in these cases we bubble up since it's a true error condition.
                }
                catch (System.IO.IOException ex)
                {
                    // hard-links are not supported or the files are on different filesystems
                    // we could go deeper and check if their filesstores are the same and opt
                    // out earlier but for now we just fall back to normal file-copy
                    suppressedException = ex;
                }
                catch ( // if the FS doesn't support hard-links
                NotSupportedException ex)
                {
                    // hard-links are not supported or the files are on different filesystems
                    // we could go deeper and check if their filesstores are the same and opt
                    // out earlier but for now we just fall back to normal file-copy
                    suppressedException = ex;
                }
                catch ( // we don't have permission to use hard-links just fall back to byte copy
                SecurityException ex)
                {
                    // hard-links are not supported or the files are on different filesystems
                    // we could go deeper and check if their filesstores are the same and opt
                    // out earlier but for now we just fall back to normal file-copy
                    suppressedException = ex;
                }
                catch ( // we don't have permission to use hard-links just fall back to byte copy
                UnauthorizedAccessException ex)
                {
                    // hard-links are not supported or the files are on different filesystems
                    // we could go deeper and check if their filesstores are the same and opt
                    // out earlier but for now we just fall back to normal file-copy
                    suppressedException = ex;
                }

                tryCopy = suppressedException != null;
            }
        }

        if (tryCopy)
        {
            try
            {
                GetDelegate().CopyFrom(from, srcFile, destFile, context);
            }
            catch (Exception ex)
            {
                if (suppressedException != null)
                {
                    ex.AddSuppressed(suppressedException);
                }

                throw;
            }
        }
    }
}