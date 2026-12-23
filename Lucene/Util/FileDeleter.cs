using Lucene.Index;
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

namespace Lucene.Util;
public sealed class FileDeleter
{
    private readonly Dictionary<string, RefCount> refCounts = new Dictionary<string, RefCount>();
    private readonly Lucene.Store.Directory directory;
    /*
     * user specified message consumer, first argument will be message type
     * second argument will be the actual message
     */
    private readonly Action<MsgType, string> messenger;
    /*
     * used to return 0 ref count
     */
    private static readonly RefCount ZERO_REF = new RefCount("");
    /// <summary>
    /// Create a new FileDeleter with a messenger consumes various verbose messages
    /// </summary>
    /// <param name = "directory">the index directory</param>
    /// <param name = "messenger">two arguments will be passed in, {@link MsgType} and the actual message in
    ///     String. Can be null if the user do not want debug infos</param>
    public FileDeleter(Lucene.Store.Directory directory, Action<MsgType, string> messenger)
    {
        this.directory = directory;
        this.messenger = messenger;
    }

    /// <summary>
    /// Types of messages this file deleter will broadcast REF: messages about reference FILE: messages
    /// about file
    /// </summary>
    public enum MsgType
    {
        REF,
        FILE
    }

    public void IncRef(ICollection<string> fileNames)
    {
        foreach (string file in fileNames)
        {
            IncRef(file);
        }
    }

    public void IncRef(string fileName)
    {
        RefCount rc = GetRefCountInternal(fileName);
        if (messenger != null)
        {
            messenger.Accept(MsgType.REF, "IncRef \"" + fileName + "\": pre-incr count is " + rc.count);
        }

        rc.IncRef();
    }

    /// <summary>
    /// Decrease ref counts for all provided files, delete them if ref counts down to 0, even on
    /// exception. Throw first exception hit, if any
    /// </summary>
    public void DecRef(ICollection<string> fileNames)
    {
        HashSet<string> toDelete = new HashSet<string>();
        Exception firstThrowable = null;
        foreach (string fileName in fileNames)
        {
            try
            {
                if (DecRef(fileName))
                {
                    toDelete.Add(fileName);
                }
            }
            catch (Exception t)
            {
                firstThrowable = IOUtils.UseOrSuppress(firstThrowable, t);
            }
        }

        try
        {
            Delete(toDelete);
        }
        catch (Exception t)
        {
            firstThrowable = IOUtils.UseOrSuppress(firstThrowable, t);
        }

        if (firstThrowable != null)
        {
            throw IOUtils.RethrowAlways(firstThrowable);
        }
    }

    /// <summary>
    /// Returns true if the file should be deleted
    /// </summary>
    private bool DecRef(string fileName)
    {
        RefCount rc = GetRefCountInternal(fileName);
        if (messenger != null)
        {
            messenger.Accept(MsgType.REF, "DecRef \"" + fileName + "\": pre-decr count is " + rc.count);
        }

        if (rc.DecRef() == 0)
        {
            refCounts.Remove(fileName);
            return true;
        }

        return false;
    }

    private RefCount GetRefCountInternal(string fileName)
    {
        return refCounts.ComputeIfAbsent(fileName,v=> new RefCount(v));
    }

    /// <summary>
    /// if the file is not yet recorded, this method will create a new RefCount object with count 0
    /// </summary>
    public void InitRefCount(string fileName)
    {
        refCounts.ComputeIfAbsent(fileName, v => new RefCount(v));
    }

    /// <summary>
    /// get ref count for a provided file, if the file is not yet recorded, this method will return 0
    /// </summary>
    public int GetRefCount(string fileName)
    {
        return refCounts.GetOrDefault(fileName, ZERO_REF).count;
    }

    /// <summary>
    /// get all files, some of them may have ref count 0
    /// </summary>
    public ISet<string> GetAllFiles()
    {
        return refCounts.KeySet();
    }

    /// <summary>
    /// return true only if file is touched and also has larger than 0 ref count
    /// </summary>
    public bool Exists(string fileName)
    {
        return refCounts.ContainsKey(fileName) && refCounts[fileName].count > 0;
    }

    /// <summary>
    /// get files that are touched but not incref'ed
    /// </summary>
    public HashSet<string> GetUnrefedFiles()
    {
        HashSet<string> unrefed = new HashSet<string>();
        foreach (var entry in refCounts.EntrySet())
        {
            RefCount rc = entry.GetValue();
            string fileName = entry.GetKey();
            if (rc.count == 0)
            {
                messenger.Accept(MsgType.FILE, "removing unreferenced file \"" + fileName + "\"");
                unrefed.Add(fileName);
            }
        }

        return unrefed;
    }

    /// <summary>
    /// delete only files that are unref'ed
    /// </summary>
    public void DeleteFilesIfNoRef(ICollection<string> files)
    {
        HashSet<string> toDelete = new HashSet<string>();
        foreach (string fileName in files)
        {
            // NOTE: it's very unusual yet possible for the
            // refCount to be present and 0: it can happen if you
            // open IW on a crashed index, and it removes a bunch
            // of unref'd files, and then you add new docs / do
            // merging, and it reuses that segment name.
            // TestCrash.testCrashAfterReopen can hit this:
            if (Exists(fileName) == false)
            {
                if (messenger != null)
                {
                    messenger.Accept(MsgType.FILE, "will delete new file \"" + fileName + "\"");
                }

                toDelete.Add(fileName);
            }
        }

        Delete(toDelete);
    }

    public void ForceDelete(string fileName)
    {
        refCounts.Remove(fileName);
        Delete(fileName);
    }

    public void DeleteFileIfNoRef(string fileName)
    {
        if (Exists(fileName) == false)
        {
            if (messenger != null)
            {
                messenger.Accept(MsgType.FILE, "will delete new file \"" + fileName + "\"");
            }

            Delete(fileName);
        }
    }

    private void Delete(ICollection<string> toDelete)
    {
        if (messenger != null)
        {
            messenger.Accept(MsgType.FILE, "now delete " + toDelete.Count + " files: " + toDelete);
        }

        // First pass: delete any segments_N files.  We do these first to be certain stale commit points
        // are removed
        // before we remove any files they reference, in case we crash right now:
        foreach (string fileName in toDelete)
        {
            if (Asserts.Enabled && !(Exists(fileName) == false))
                throw new InvalidOperationException("Exists(fileName)==false");
            if (fileName.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal))
            {
                Delete(fileName);
            }
        }

        // Only delete other files if we were able to remove the segments_N files; this way we never
        // leave a corrupt commit in the index even in the presence of virus checkers:
        foreach (string fileName in toDelete)
        {
            if (Asserts.Enabled && !(Exists(fileName) == false))
                throw new InvalidOperationException("Exists(fileName)==false");
            if (fileName.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal) == false)
            {
                Delete(fileName);
            }
        }
    }

    private void Delete(string fileName)
    {
        try
        {
            directory.DeleteFile(fileName);
        }
        catch (System.IO.FileNotFoundException e)
        {
            if (Constants.WINDOWS)
            {
            }
            else
            {
                throw;
            }
        }
    }

    /// <summary>
    /// Tracks the reference count for a single index file:
    /// </summary>
    public sealed class RefCount
    {
        // fileName used only for better assert error messages
        internal readonly string fileName;
        internal bool initDone;
        internal RefCount(string fileName)
        {
            this.fileName = fileName;
        }

        internal int count;
        public int IncRef()
        {
            if (initDone == false)
            {
                initDone = true;
            }
            else
            {
                if (Asserts.Enabled && !(count > 0))
                    throw new InvalidOperationException(Thread.CurrentThread.GetName() + ": RefCount is 0 pre-increment for file \"" + fileName + "\"");
            }

            return ++count;
        }

        public int DecRef()
        {
            if (Asserts.Enabled && !(count > 0))
                throw new InvalidOperationException(Thread.CurrentThread.GetName() + ": RefCount is 0 pre-decrement for file \"" + fileName + "\"");
            return --count;
        }
    }
}