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

public class TestJUnitRuleOrder : WithNestedTests
{
    internal static List<string> stack;
    public TestJUnitRuleOrder() : base(true)
    {
    }

    public class Nested : WithNestedTests.AbstractNestedTest
    {
        [Before]
        public virtual void Before()
        {
            stack.Add("@Before");
        }

        [After]
        public virtual void After()
        {
            stack.Add("@After");
        }

        public TestRule testRule = new AnonymousTestRule();
        private sealed class AnonymousStatement : Statement
        {
            public void Evaluate()
            {
                stack.Add("@Rule before");
                @base.Evaluate();
                stack.Add("@Rule after");
            }

            private readonly Statement @base;
            public AnonymousStatement(Statement @base)
            {
                this.@base = @base;
            }
        }

        private sealed class AnonymousTestRule : TestRule
        {
            public Statement Apply(Statement @base, Description description)
            {
                return new AnonymousStatement(@base);
            }
        }

        [Fact]
        public virtual void Test()
        {
        }

        [BeforeClass]
        public static void BeforeClassCleanup()
        {
            stack = new List<string>();
        }

        [AfterClass]
        public static void AfterClassCheck()
        {
            stack.Add("@AfterClass");
        }
    }

    [Fact]
    public virtual void TestRuleOrder()
    {
        JUnitCore.RunClasses(typeof(Nested));
        DummyAssert.AssertEquals(new List<string> { "@Rule before", "@Before", "@After", "@Rule after", "@AfterClass" }, stack);
    }
}
