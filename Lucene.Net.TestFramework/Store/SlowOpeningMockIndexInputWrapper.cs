using Lucene.Internal.Tests;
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

namespace Lucene.Tests.Store;
internal class SlowOpeningMockIndexInputWrapper : MockIndexInputWrapper
{
    static SlowOpeningMockIndexInputWrapper()
    {
        TestSecrets.GetFilterInputIndexAccess()(typeof(SlowOpeningMockIndexInputWrapper));
    }

    public SlowOpeningMockIndexInputWrapper(MockDirectoryWrapper dir, string name, IndexInput @delegate, bool confined) : base(dir, name, @delegate, null, confined)
    {
        try
        {
            Thread.Sleep(50);
        }
        catch (System.Threading.ThreadInterruptedException ie)
        {
            try
            {
                base.Dispose();
            }
            catch (Exception _)
            {
            }

            throw new Lucene.Util.ThreadInterruptedException(ie);
        }
    }
}