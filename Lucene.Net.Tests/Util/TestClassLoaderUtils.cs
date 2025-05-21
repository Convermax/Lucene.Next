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

namespace Org.Apache.Lucene.Util;
public class TestClassLoaderUtils : LuceneTestCase
{
    public virtual void TestParentChild()
    {
        ClassLoader parent = GetType().GetClassLoader();
        ClassLoader child = URLClassLoader.NewInstance(new Uri[0], parent);
        AssertTrue(CheckNoPerms(parent, parent));
        AssertTrue(CheckNoPerms(child, child));
        AssertTrue(CheckNoPerms(parent, child));
        AssertFalse(CheckNoPerms(child, parent));
    }

    private bool CheckNoPerms(ClassLoader parent, ClassLoader child)
    {
        return RunWithRestrictedPermissions((() => ClassLoaderUtils.IsParentClassLoader(parent, child)));
    }
}