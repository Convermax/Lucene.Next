using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Store;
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

namespace Org.Apache.Lucene.Search;
public class TestKnnByteVectorQueryMMap : TestKnnByteVectorQuery
{
    protected override BaseDirectoryWrapper NewDirectoryForTest()
    {
        try
        {
            return new MockDirectoryWrapper(Random(), new MMapDirectory(CreateTempDir("TestKnnByteVectorQueryMMap")));
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(e);
        }
    }
}