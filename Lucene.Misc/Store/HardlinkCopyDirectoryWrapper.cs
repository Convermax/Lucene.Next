using Lucene.Store;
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
        if (fromUnwrapped is FSDirectory && toUnwrapped is FSDirectory)
        {
            System.IO.DirectoryInfo fromPath = ((FSDirectory)(fromUnwrapped)).GetDirectory();
            System.IO.DirectoryInfo toPath = ((FSDirectory)(toUnwrapped)).GetDirectory();
            if (Files.IsReadable(fromPath.Resolve(srcFile)) && Files.IsWritable(toPath))
            {
                // only try hardlinks if we have permission to access the files
                // if not super.copyFrom() will give us the right exceptions
                suppressedException = DoPrivileged((() =>
                {
                    try
                    {
                        Files.CreateLink(toPath.Resolve(destFile), fromPath.Resolve(srcFile));
                    }
                    catch (FileNotFoundException ex)
                    {
                        // in these cases we bubble up since it's a true error condition.
                        return ex;
                    }
                    catch (System.IO.FileNotFoundException ex)
                    {
                        // in these cases we bubble up since it's a true error condition.
                        return ex;
                    }
                    catch (FileAlreadyExistsException ex)
                    {
                        // in these cases we bubble up since it's a true error condition.
                        return ex;
                    }
                    catch (System.IO.IOException ex)
                    {
                        // hard-links are not supported or the files are on different filesystems
                        // we could go deeper and check if their filesstores are the same and opt
                        // out earlier but for now we just fall back to normal file-copy
                        return ex;
                    }
                    catch ( // if the FS doesn't support hard-links
                    UnsupportedOperationException ex)
                    {
                        // hard-links are not supported or the files are on different filesystems
                        // we could go deeper and check if their filesstores are the same and opt
                        // out earlier but for now we just fall back to normal file-copy
                        return ex;
                    }
                    catch ( // we don't have permission to use hard-links just fall back to byte copy
                    SecurityException ex)
                    {
                        // hard-links are not supported or the files are on different filesystems
                        // we could go deeper and check if their filesstores are the same and opt
                        // out earlier but for now we just fall back to normal file-copy
                        return ex;
                    }

                    return null;
                }));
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

                throw ex;
            }
        }
    }

    // Extracted to a method to give the SuppressForbidden annotation the smallest possible scope
    [SuppressForbidden(reason: "security manager")]
    private static T DoPrivileged<T>(PrivilegedAction<T> action)
    {
        return AccessController.DoPrivileged(action);
    }
}