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
public sealed class TrackingDirectoryWrapper : FilterDirectory
{
    private readonly HashSet<string> createdFileNames = Collections.SynchronizedSet(new HashSet<string>());
    public TrackingDirectoryWrapper(Org.Apache.Lucene.Store.Directory @in) : base(@in)
    {
    }

    public override void DeleteFile(string name)
    {
        @in.DeleteFile(name);
        createdFileNames.Remove(name);
    }

    public override Org.Apache.Lucene.Store.IndexOutput CreateOutput(string name, Org.Apache.Lucene.Store.IOContext context)
    {
        Org.Apache.Lucene.Store.IndexOutput output = @in.CreateOutput(name, context);
        createdFileNames.Add(name);
        return output;
    }

    public override Org.Apache.Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Org.Apache.Lucene.Store.IOContext context)
    {
        Org.Apache.Lucene.Store.IndexOutput tempOutput = @in.CreateTempOutput(prefix, suffix, context);
        createdFileNames.Add(tempOutput.GetName());
        return tempOutput;
    }

    public override void CopyFrom(Org.Apache.Lucene.Store.Directory from, string src, string dest, Org.Apache.Lucene.Store.IOContext context)
    {
        @in.CopyFrom(from, src, dest, context);
        createdFileNames.Add(dest);
    }

    public override void Rename(string source, string dest)
    {
        @in.Rename(source, dest);
        lock (createdFileNames)
        {
            createdFileNames.Add(dest);
            createdFileNames.Remove(source);
        }
    }

    /// <summary>
    /// NOTE: returns a copy of the created files.
    /// </summary>
    public HashSet<string> GetCreatedFiles()
    {
        return new HashSet(createdFileNames);
    }

    public void ClearCreatedFiles()
    {
        createdFileNames.Clear();
    }
}