using Lucene.Store;

namespace Lucene.Misc.Store;

/// <summary>
/// <para>
/// This directory wrapper overrides <c>Directory.CopyFrom(Directory, string, string, IOContext)</c>
/// in order to optionally use a hard-link instead of a full byte by byte file copy if applicable.
/// Hard-links are only used if the underlying filesystem supports it and if the <c>java.nio.file.LinkPermission</c> "hard" is granted.
/// </para>
/// <para>
/// <b>NOTE:</b> Using hard-links changes the copy semantics of <c>Directory.CopyFrom(Directory, string, string, IOContext)</c>. When hard-links are used changes to
/// the source file will be reflected in the target file and vice-versa. Within Lucene, files are
/// write once and should not be modified after they have been written. This directory should not be
/// used in situations where files change after they have been written.
/// </para>
/// </summary>
public sealed class HardlinkCopyDirectoryWrapper : FilterDirectory
{
    /// <summary>
    /// Creates a new HardlinkCopyDirectoryWrapper delegating to the given directory
    /// </summary>
    public HardlinkCopyDirectoryWrapper(Directory @in) : base(@in)
    {
    }

    public override void CopyFrom(Directory from, string srcFile, string destFile, IOContext context)
    {
        Directory fromUnwrapped = FilterDirectory.Unwrap(from);
        Directory toUnwrapped = FilterDirectory.Unwrap(this);
        // try to unwrap to FSDirectory - we might be able to just create hard-links of these files and
        // save copying
        // the entire file.
        Exception suppressedException = null;
        bool tryCopy = true;
        if (fromUnwrapped is FSDirectory fromFsDir && toUnwrapped is FSDirectory toFsDir)
        {
            FileSystemInfo fromPath = fromFsDir.GetDirectory();
            FileSystemInfo toPath = toFsDir.GetDirectory();
            if (Files.Exists(fromPath.Resolve(srcFile)) && Files.Exists(toPath))
            {
                // only try hardlinks if we have permission to access the files
                // if not super.copyFrom() will give us the right exceptions
                try
                {
                    Files.CreateHardLink(toPath.Resolve(destFile), fromPath.Resolve(srcFile));
                }
                catch (FileNotFoundException ex)
                {
                    suppressedException = ex; // in these cases we bubble up since it's a true error condition.
                }
                catch (FileAlreadyExistsException ex)
                {
                    suppressedException = ex; // in these cases we bubble up since it's a true error condition.
                }
                catch (IOException ex)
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
