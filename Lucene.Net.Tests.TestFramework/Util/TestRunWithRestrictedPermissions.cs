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

namespace Org.Apache.Lucene.Tests.Util;
public class TestRunWithRestrictedPermissions : LuceneTestCase
{
    public virtual void TestDefaultsPass()
    {
        RunWithRestrictedPermissions(this.DoSomeForbiddenStuff(), new AllPermission());
    }

    public virtual void TestNormallyAllowedStuff()
    {
        ExpectThrows(typeof(SecurityException), (() => RunWithRestrictedPermissions(this.DoSomeForbiddenStuff())));
    }

    public virtual void TestCompletelyForbidden1()
    {
        ExpectThrows(typeof(SecurityException), (() => RunWithRestrictedPermissions(this.DoSomeCompletelyForbiddenStuff())));
    }

    public virtual void TestCompletelyForbidden2()
    {
        ExpectThrows(typeof(SecurityException), (() => RunWithRestrictedPermissions(this.DoSomeCompletelyForbiddenStuff(), new AllPermission())));
    }

    private DummyVoid DoSomeForbiddenStuff()
    {
        CreateTempDir("cannot_create_temp_folder");
        // Void
        return null;
    }

    // something like this should not never pass!!
    private DummyVoid DoSomeCompletelyForbiddenStuff()
    {
        Files.CreateFile(Paths["denied"]);
        // Void
        return null;
    }
}