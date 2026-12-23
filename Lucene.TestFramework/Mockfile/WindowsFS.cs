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
public class WindowsFS : HandleTrackingFS
{
    // This map also supports fileKey -> Path -> counts
    // which is important to effectively support renames etc.
    // in the rename case we have to transfer ownership but need to make sure we only transfer
    // ownership for
    // the path we rename ie. hardlinks will still resolve to the same key
    internal readonly Dictionary<object, Dictionary<System.IO.FileSystemInfo, int>> openFiles = new Dictionary<object, Dictionary<System.IO.FileSystemInfo, int>>();
    // TODO: try to make this as realistic as possible... it depends e.g. how you
    // open files, if you map them, etc, if you can delete them (Uwe knows the rules)
    // TODO: add case-insensitivity
    /// <summary>
    /// Create a new instance, wrapping the delegate filesystem to act like Windows.
    /// </summary>
    /// <param name = "delegate">delegate filesystem to wrap.</param>
    public WindowsFS(FileSystem @delegate) : base("windows://", @delegate)
    {
    }

    /// <summary>
    /// Returns file "key" (e.g. inode) for the specified path
    /// </summary>
    private object GetKey(System.IO.FileSystemInfo existing)
    {
        // the key may be null, e.g. on real Windows!
        // in that case we fallback to the file path as key.
        return Optional<object>.OfNullable(Files.ReadAttributes(existing, typeof(BasicFileAttributes)).FileKey()).OrElse(existing);
    }

    protected override void OnOpen(System.IO.FileSystemInfo path, object stream)
    {
        lock (openFiles)
        {
            object key = GetKey(path);
            // we have to read the key under the lock otherwise me might leak the openFile handle
            // if we concurrently delete or move this file.
            Dictionary<System.IO.FileSystemInfo, int> pathMap = openFiles.ComputeIfAbsent(key, ((_) => new Dictionary<System.IO.FileSystemInfo, int>()));
            pathMap.Put(path, pathMap.GetOrDefault(path, 0) + 1);
        }
    }

    protected override void OnClose(System.IO.FileSystemInfo path, object stream)
    {
        lock (openFiles)
        {
            // we have to read the key under the lock; otherwise concurrent move might change the inode
            // of the path and therefore the key, meaning won't be able to find it in openFiles
            object key = GetKey(path);
            openFiles.TryGetValue(key, out Dictionary<System.IO.FileSystemInfo, int>? pathMap);
            if (Asserts.Enabled && !(pathMap != null))
                throw new InvalidOperationException("no open file for key " + key + " on path " + path);
            if (Asserts.Enabled && !(pathMap.ContainsKey(path)))
                throw new InvalidOperationException("pathMap.ContainsKey(path)");
            if (pathMap.TryGetValue(path, out int v))
            {
                if (v == 1)
                {
                    pathMap.Remove(path);
                }
                else
                {
                    v = v- 1;
                    pathMap.Put(path, v);
                }
            }

            if (pathMap.IsEmpty())
            {
                openFiles.Remove(key);
            }
        }
    }

    private object GetKeyOrNull(System.IO.FileSystemInfo path)
    {
        try
        {
            return GetKey(path);
        }
        catch (Exception _)
        {
        }

        return null;
    }

    /// <summary>
    /// Checks that it's ok to delete {@code Path}. If the file is still open, it throws
    /// IOException("access denied").
    /// </summary>
    private void CheckDeleteAccess(System.IO.FileSystemInfo path)
    {
        object key = GetKeyOrNull(path);
        if (key != null)
        {
            lock (openFiles)
            {
                if (openFiles.ContainsKey(key))
                {
                    throw new System.IO.IOException("access denied: " + path);
                }
            }
        }
    }

    public override void Delete(System.IO.FileSystemInfo path)
    {
        lock (openFiles)
        {
            CheckDeleteAccess(path);
            base.Delete(path);
        }
    }

    public override void Move(System.IO.FileSystemInfo source, System.IO.FileSystemInfo target, params CopyOption[] options)
    {
        lock (openFiles)
        {
            CheckDeleteAccess(source);
            object key = GetKeyOrNull(target);
            base.Move(source, target, options);
            if (key != null)
            {
                object newKey = GetKey(target);
                if (newKey.Equals(key) == false)
                {
                    // we need to transfer ownership here if we have open files on this file since the
                    // getKey() method will
                    // return a different i-node next time we call it with the target path and our onClose
                    // method will
                    // trip an assert
                    if (openFiles.TryGetValue(key, out Dictionary<System.IO.FileSystemInfo, int>? map) && map != null)
                    {
                        if (map.Remove(target, out int v))
                        {
                            Dictionary<System.IO.FileSystemInfo, int> pathIntegerMap = openFiles.ComputeIfAbsent(newKey, ((_) => new Dictionary<System.IO.FileSystemInfo, int>()));
                            int existingValue = pathIntegerMap.GetOrDefault(target, 0);
                            pathIntegerMap.Put(target, existingValue + v);
                        }

                        if (map.IsEmpty())
                        {
                            openFiles.Remove(key);
                        }
                    }
                }
            }
        }
    }

    public override bool DeleteIfExists(System.IO.FileSystemInfo path)
    {
        lock (openFiles)
        {
            CheckDeleteAccess(path);
            return base.DeleteIfExists(path);
        }
    }

    public override FilterPath WrapPath(System.IO.FileSystemInfo path)
    {
        return new WindowsPath(path, fileSystem);
    }
}