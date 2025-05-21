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

namespace Org.Apache.Lucene.Store;
public class FileSwitchDirectory : Org.Apache.Lucene.Store.Directory
{
    private readonly Org.Apache.Lucene.Store.Directory secondaryDir;
    private readonly Org.Apache.Lucene.Store.Directory primaryDir;
    private readonly HashSet<string> primaryExtensions;
    private bool doClose;
    private static readonly Regex EXT_PATTERN = Pattern.Compile("\\.([a-zA-Z]+)");
    public FileSwitchDirectory(HashSet<string> primaryExtensions, Org.Apache.Lucene.Store.Directory primaryDir, Org.Apache.Lucene.Store.Directory secondaryDir, bool doClose)
    {
        if (primaryExtensions.Contains("tmp"))
        {
            throw new ArgumentException("tmp is a reserved extension");
        }

        this.primaryExtensions = primaryExtensions;
        this.primaryDir = primaryDir;
        this.secondaryDir = secondaryDir;
        this.doClose = doClose;
    }

    /// <summary>
    /// Return the primary directory
    /// </summary>
    public virtual Org.Apache.Lucene.Store.Directory GetPrimaryDir()
    {
        return primaryDir;
    }

    /// <summary>
    /// Return the secondary directory
    /// </summary>
    public virtual Org.Apache.Lucene.Store.Directory GetSecondaryDir()
    {
        return secondaryDir;
    }

    public override Org.Apache.Lucene.Store.Lock ObtainLock(string name)
    {
        return GetDirectory(name).ObtainLock(name);
    }

    public override void Dispose()
    {
        if (doClose)
        {
            IOUtils.Dispose(primaryDir, secondaryDir);
            doClose = false;
        }
    }

    public override string[] ListAll()
    {
        IList<string> files = new List();
        // in this case, we don't want to throw a NoSuchFileException
        System.IO.FileNotFoundException exc = null;
        try
        {
            foreach (string f in primaryDir.ListAll())
            {
                string ext = GetExtension(f);
                // and MMap as a secondary to only mmap files like docvalues or term dictionaries.
                if (primaryExtensions.Contains(ext))
                {
                    files.Add(f);
                }
            }
        }
        catch (System.IO.FileNotFoundException e)
        {
            exc = e;
        }

        try
        {
            foreach (string f in secondaryDir.ListAll())
            {
                string ext = GetExtension(f);
                if (primaryExtensions.Contains(ext) == false)
                {
                    files.Add(f);
                }
            }
        }
        catch (System.IO.FileNotFoundException e)
        {
            // rethrow the first.
            if (exc != null)
            {
                throw exc;
            }

            // and the primary is empty.
            if (files.IsEmpty())
            {
                throw e;
            }
        }

        // and the secondary is empty.
        if (exc != null && files.IsEmpty())
        {
            throw exc;
        }

        string[] result = files.ToArray(new string[files.Count]);
        DummyArrays.Sort(result);
        return result;
    }

    /// <summary>
    /// Utility method to return a file's extension.
    /// </summary>
    public static string GetExtension(string name)
    {
        int i = name.LastIndexOf('.');
        if (i == -1)
        {
            return "";
        }

        string ext = name.Substring(i + 1);
        if (ext.Equals("tmp"))
        {
            Matcher matcher = EXT_PATTERN.Matcher(name.Substring(0, i + 1));
            if (matcher.Find())
            {
                return matcher.Group(1);
            }
        }

        return ext;
    }

    private Org.Apache.Lucene.Store.Directory GetDirectory(string name)
    {
        string ext = GetExtension(name);
        if (primaryExtensions.Contains(ext))
        {
            return primaryDir;
        }
        else
        {
            return secondaryDir;
        }
    }

    public override void DeleteFile(string name)
    {
        if (GetDirectory(name) == primaryDir)
        {
            primaryDir.DeleteFile(name);
        }
        else
        {
            secondaryDir.DeleteFile(name);
        }
    }

    public override long FileLength(string name)
    {
        return GetDirectory(name).FileLength(name);
    }

    public override Org.Apache.Lucene.Store.IndexOutput CreateOutput(string name, Org.Apache.Lucene.Store.IOContext context)
    {
        return GetDirectory(name).CreateOutput(name, context);
    }

    public override Org.Apache.Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Org.Apache.Lucene.Store.IOContext context)
    {
        // map to the right directory.
        string tmpFileName = GetTempFileName(prefix, suffix, 0);
        return GetDirectory(tmpFileName).CreateTempOutput(prefix, suffix, context);
    }

    public override void Sync(Collection<string> names)
    {
        IList<string> primaryNames = new List();
        IList<string> secondaryNames = new List();
        foreach (string name in names)
            if (primaryExtensions.Contains(GetExtension(name)))
            {
                primaryNames.Add(name);
            }
            else
            {
                secondaryNames.Add(name);
            }

        primaryDir.Sync(primaryNames);
        secondaryDir.Sync(secondaryNames);
    }

    public override void Rename(string source, string dest)
    {
        Org.Apache.Lucene.Store.Directory sourceDir = GetDirectory(source);
        // always have the same extension ("")
        if (sourceDir != GetDirectory(dest))
        {
            throw new AtomicMoveNotSupportedException(source, dest, "source and dest are in different directories");
        }

        sourceDir.Rename(source, dest);
    }

    public override void SyncMetaData()
    {
        primaryDir.SyncMetaData();
        secondaryDir.SyncMetaData();
    }

    public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
    {
        return GetDirectory(name).OpenInput(name, context);
    }

    public override HashSet<string> GetPendingDeletions()
    {
        HashSet<string> primaryDeletions = primaryDir.GetPendingDeletions();
        HashSet<string> secondaryDeletions = secondaryDir.GetPendingDeletions();
        if (primaryDeletions.IsEmpty() && secondaryDeletions.IsEmpty())
        {
            return Collections.EmptySet();
        }
        else
        {
            HashSet<string> combined = new HashSet();
            combined.AddAll(primaryDeletions);
            combined.AddAll(secondaryDeletions);
            return Collections.UnmodifiableSet(combined);
        }
    }
}