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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Mockfile;
public class VerboseFS : FilterFileSystemProvider
{
    internal readonly InfoStream infoStream;
    internal readonly System.IO.DirectoryInfo root;
    /// <summary>
    /// Create a new instance, recording major filesystem write activities (create, delete, etc) to the
    /// specified {@code InfoStream}.
    /// </summary>
    /// <param name = "delegate">delegate filesystem to wrap.</param>
    /// <param name = "infoStream">infoStream to send messages to. The component for messages is named "FS".</param>
    public VerboseFS(FileSystem @delegate, InfoStream infoStream) : base("verbose://", @delegate)
    {
        this.infoStream = infoStream;
        this.root = this.GetFileSystem(null).GetPath(".").ToAbsolutePath().Normalize();
    }

    /// <summary>
    /// Records message, and rethrows exception if not null
    /// </summary>
    private void Sop(string text, Exception exception)
    {
        if (exception == null)
        {
            if (infoStream.IsEnabled("FS"))
            {
                infoStream.Message("FS", text);
            }
        }
        else
        {
            if (infoStream.IsEnabled("FS"))
            {
                infoStream.Message("FS", text + " (FAILED: " + exception + ")");
            }

            throw IOUtils.RethrowAlways(exception);
        }
    }

    private string Path(System.IO.DirectoryInfo path)
    {
        path = root.Relativize(path.ToAbsolutePath().Normalize());
        return path.ToString();
    }

    public override void CreateDirectory(System.IO.DirectoryInfo dir, params FileAttribute<object>[] attrs)
    {
        Exception exception = null;
        try
        {
            base.CreateDirectory(dir, attrs);
        }
        catch (Exception t)
        {
            exception = t;
        }
        finally
        {
            Sop("createDirectory: " + Path(dir), exception);
        }
    }

    public override void Delete(System.IO.DirectoryInfo path)
    {
        Exception exception = null;
        try
        {
            base.Delete(path);
        }
        catch (Exception t)
        {
            exception = t;
        }
        finally
        {
            Sop("delete: " + Path(path), exception);
        }
    }

    public override void Copy(System.IO.DirectoryInfo source, System.IO.DirectoryInfo target, params CopyOption[] options)
    {
        Exception exception = null;
        try
        {
            base.Copy(source, target, options);
        }
        catch (Exception t)
        {
            exception = t;
        }
        finally
        {
            Sop("copy" + DummyArrays.ToString(options) + ": " + Path(source) + " -> " + Path(target), exception);
        }
    }

    public override void Move(System.IO.DirectoryInfo source, System.IO.DirectoryInfo target, params CopyOption[] options)
    {
        Exception exception = null;
        try
        {
            base.Move(source, target, options);
        }
        catch (Exception t)
        {
            exception = t;
        }
        finally
        {
            Sop("move" + DummyArrays.ToString(options) + ": " + Path(source) + " -> " + Path(target), exception);
        }
    }

    public override void SetAttribute(System.IO.DirectoryInfo path, string attribute, object value, params LinkOption[] options)
    {
        Exception exception = null;
        try
        {
            base.SetAttribute(path, attribute, value, options);
        }
        catch (Exception t)
        {
            exception = t;
        }
        finally
        {
            Sop("setAttribute[" + attribute + "=" + value + "]: " + Path(path), exception);
        }
    }

    public override System.IO.Stream NewOutputStream(System.IO.DirectoryInfo path, params OpenOption[] options)
    {
        Exception exception = null;
        try
        {
            return base.NewOutputStream(path, options);
        }
        catch (Exception t)
        {
            exception = t;
        }
        finally
        {
            Sop("newOutputStream" + DummyArrays.ToString(options) + ": " + Path(path), exception);
        }

        throw new InvalidOperationException();
    }

    private bool ContainsDestructive(HashSet<OpenOption> options)
    {
        return (options.Contains(StandardOpenOption.APPEND) || options.Contains(StandardOpenOption.WRITE) || options.Contains(StandardOpenOption.DELETE_ON_CLOSE));
    }

    public override FileChannel NewFileChannel(System.IO.DirectoryInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
    {
        Exception exception = null;
        try
        {
            return base.NewFileChannel(path, options, attrs);
        }
        catch (Exception t)
        {
            exception = t;
        }
        finally
        {
            if (ContainsDestructive(options))
            {
                Sop("newFileChannel" + options + ": " + Path(path), exception);
            }
            else
            {
                if (exception != null)
                {
                    throw IOUtils.RethrowAlways(exception);
                }
            }
        }

        throw new InvalidOperationException();
    }

    public override AsynchronousFileChannel NewAsynchronousFileChannel(System.IO.DirectoryInfo path, HashSet<OpenOption> options, ExecutorService executor, params FileAttribute<object>[] attrs)
    {
        Exception exception = null;
        try
        {
            return base.NewAsynchronousFileChannel(path, options, executor, attrs);
        }
        catch (Exception t)
        {
            exception = t;
        }
        finally
        {
            if (ContainsDestructive(options))
            {
                Sop("newAsynchronousFileChannel" + options + ": " + Path(path), exception);
            }
            else
            {
                if (exception != null)
                {
                    throw IOUtils.RethrowAlways(exception);
                }
            }
        }

        throw new InvalidOperationException();
    }

    public override SeekableByteChannel NewByteChannel(System.IO.DirectoryInfo path, HashSet<OpenOption> options, params FileAttribute<object>[] attrs)
    {
        Exception exception = null;
        try
        {
            return base.NewByteChannel(path, options, attrs);
        }
        catch (Exception t)
        {
            exception = t;
        }
        finally
        {
            if (ContainsDestructive(options))
            {
                Sop("newByteChannel" + options + ": " + Path(path), exception);
            }
            else
            {
                if (exception != null)
                {
                    throw IOUtils.RethrowAlways(exception);
                }
            }
        }

        throw new InvalidOperationException();
    }

    public override void CreateSymbolicLink(System.IO.DirectoryInfo link, System.IO.DirectoryInfo target, params FileAttribute<object>[] attrs)
    {
        Exception exception = null;
        try
        {
            base.CreateSymbolicLink(link, target, attrs);
        }
        catch (Exception t)
        {
            exception = t;
        }
        finally
        {
            Sop("createSymbolicLink: " + Path(link) + " -> " + Path(target), exception);
        }
    }

    public override void CreateLink(System.IO.DirectoryInfo link, System.IO.DirectoryInfo existing)
    {
        Exception exception = null;
        try
        {
            base.CreateLink(link, existing);
        }
        catch (Exception t)
        {
            exception = t;
        }
        finally
        {
            Sop("createLink: " + Path(link) + " -> " + Path(existing), exception);
        }
    }

    public override bool DeleteIfExists(System.IO.DirectoryInfo path)
    {
        Exception exception = null;
        try
        {
            return base.DeleteIfExists(path);
        }
        catch (Exception t)
        {
            exception = t;
        }
        finally
        {
            Sop("deleteIfExists: " + Path(path), exception);
        }

        throw new InvalidOperationException();
    }
}