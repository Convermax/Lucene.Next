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

namespace Lucene.Tests.Store;
public sealed class RawDirectoryWrapper : BaseDirectoryWrapper
{
    public RawDirectoryWrapper(Lucene.Store.Directory @delegate) : base(@delegate)
    {
    }

    public override void CopyFrom(Lucene.Store.Directory from, string src, string dest, Lucene.Store.IOContext context)
    {
        @in.CopyFrom(from, src, dest, context);
    }

    public override Lucene.Store.ChecksumIndexInput OpenChecksumInput(string name)
    {
        return @in.OpenChecksumInput(name);
    }
}