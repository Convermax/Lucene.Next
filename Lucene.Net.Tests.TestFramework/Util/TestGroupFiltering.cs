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

namespace Lucene.Tests.Util;
public class TestGroupFiltering : LuceneTestCase
{
    [TestGroup(enabled: false)]
    public class FooAttribute : System.Attribute
    {
    }

    [TestGroup(enabled: false)]
    public class BarAttribute : System.Attribute
    {
    }

    [TestGroup(enabled: false)]
    public class JiraAttribute : System.Attribute
    {
        public string bug { get; private init; }

        public JiraAttribute(string bug)
        {
            this.bug = bug;
        }
    }

    [Foo]
    public virtual void TestFoo()
    {
    }

    [Foo]
    [Bar]
    public virtual void TestFooBar()
    {
    }

    [Bar]
    public virtual void TestBar()
    {
    }

    [Jira(bug: "JIRA bug reference")]
    public virtual void TestJira()
    {
    }
}