using Lucene.Tests.Util;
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

namespace Lucene.Internal.Vectorization;
public abstract class BaseVectorizationTestCase : LuceneTestCase
{
    protected static readonly VectorizationProvider LUCENE_PROVIDER = DefaultProvider();
    protected static readonly VectorizationProvider PANAMA_OR_NATIVE_PROVIDER = MaybePanamaOrNativeProvider();
    [BeforeClass]
    public static void BeforeClass()
    {
        AssumeTrue("Test only works when JDK's vector incubator module is enabled.", PANAMA_OR_NATIVE_PROVIDER.GetType() != LUCENE_PROVIDER.GetType());
    }

    public static VectorizationProvider DefaultProvider()
    {
        return new DefaultVectorizationProvider();
    }

    public static VectorizationProvider MaybePanamaOrNativeProvider()
    {
        return VectorizationProvider.Lookup(true);
    }
}