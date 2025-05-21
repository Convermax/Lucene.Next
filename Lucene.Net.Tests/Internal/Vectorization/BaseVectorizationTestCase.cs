using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Internal.Vectorization;
public abstract class BaseVectorizationTestCase : LuceneTestCase
{
    protected static readonly VectorizationProvider LUCENE_PROVIDER = new DefaultVectorizationProvider();
    protected static readonly VectorizationProvider PANAMA_PROVIDER = VectorizationProvider.Lookup(true);
    public static void BeforeClass()
    {
        AssumeTrue("Test only works when JDK's vector incubator module is enabled.", PANAMA_PROVIDER.GetType() != LUCENE_PROVIDER.GetType());
    }
}