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

namespace Lucene.Index;
internal sealed class TrackingTmpOutputDirectoryWrapper : FilterDirectory
{
    private readonly Dictionary<string, string> fileNames = new Dictionary<string, string>();
    internal TrackingTmpOutputDirectoryWrapper(Lucene.Store.Directory @in) : base(@in)
    {
    }

    public override Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext context)
    {
        Lucene.Store.IndexOutput output = base.CreateTempOutput(name, "", context);
        fileNames.Put(name, output.GetName());
        return output;
    }

    public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
    {
        // keep the original file name if no match, it might be a temp file already
        string tmpName = fileNames.GetOrDefault(name, name);
        return base.OpenInput(tmpName, context);
    }

    public override void CopyFrom(Lucene.Store.Directory from, string src, string dest, Lucene.Store.IOContext context)
    {
        // the inherited failure cleanup would delete dest, but createOutput() redirects dest to a
        // temp file; on failure remove the mapping and delete the temp file instead
        try
        {
            using (IndexInput @is = from.OpenInput(src, Lucene.Store.IOContext.READONCE))
            using (Lucene.Store.IndexOutput os = CreateOutput(dest, context))
            {
                os.CopyBytes(@is, @is.Length());
            }
        }
        catch (Exception t)
        {
            string tmpName = fileNames.RemoveAt(dest);
            if (tmpName != null)
            {
                IOUtils.DeleteFilesSuppressingExceptions(t, @in, tmpName);
            }

            throw;
        }
    }

    public Dictionary<string, string> GetTemporaryFiles()
    {
        return fileNames;
    }
}