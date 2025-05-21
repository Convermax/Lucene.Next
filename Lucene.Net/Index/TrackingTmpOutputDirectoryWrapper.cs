using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Index;
internal sealed class TrackingTmpOutputDirectoryWrapper : FilterDirectory
{
    private readonly Dictionary<string, string> fileNames = new Dictionary();
    internal TrackingTmpOutputDirectoryWrapper(Org.Apache.Lucene.Store.Directory @in) : base(@in)
    {
    }

    public override Org.Apache.Lucene.Store.IndexOutput CreateOutput(string name, Org.Apache.Lucene.Store.IOContext context)
    {
        Org.Apache.Lucene.Store.IndexOutput output = base.CreateTempOutput(name, "", context);
        fileNames.Put(name, output.GetName());
        return output;
    }

    public override IndexInput OpenInput(string name, Org.Apache.Lucene.Store.IOContext context)
    {
        // keep the original file name if no match, it might be a temp file already
        string tmpName = fileNames.GetOrDefault(name, name);
        return base.OpenInput(tmpName, context);
    }

    public Dictionary<string, string> GetTemporaryFiles()
    {
        return fileNames;
    }
}