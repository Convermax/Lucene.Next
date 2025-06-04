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
using System.Reflection;

namespace Lucene.Index;
public class TestFilterIndexInput : TestIndexInput
{
    public override IndexInput GetIndexInput(long len)
    {
        return new FilterIndexInput("wrapped foo", new InterceptingIndexInput("foo", len));
    }

    public virtual void TestRawFilterIndexInputRead()
    {
        for (int i = 0; i < 10; i++)
        {
            Random random = Random();
            Lucene.Store.Directory dir = NewDirectory();
            Lucene.Store.IndexOutput os = dir.CreateOutput("foo", NewIOContext(random));
            os.WriteBytes(READ_TEST_BYTES, READ_TEST_BYTES.Length);
            os.Dispose();
            IndexInput @is = new FilterIndexInput("wrapped foo", dir.OpenInput("foo", NewIOContext(random)));
            CheckReads(@is, typeof(System.IO.IOException));
            CheckSeeksAndSkips(@is, random);
            @is.Dispose();
            os = dir.CreateOutput("bar", NewIOContext(random));
            os.WriteBytes(RANDOM_TEST_BYTES, RANDOM_TEST_BYTES.Length);
            os.Dispose();
            @is = new FilterIndexInput("wrapped bar", dir.OpenInput("bar", NewIOContext(random)));
            CheckRandomReads(@is);
            CheckSeeksAndSkips(@is, random);
            @is.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestOverrides()
    {
        foreach (MethodInfo m in typeof(FilterIndexInput).GetMethods())
        {
            if (m.Name.ToLowerInvariant().Contains("clone"))
            {
                // special case
                continue;
            }

            if (m.DeclaringType == typeof(FilterIndexInput))
            {
                // verify that only abstract methods are overridden
                MethodInfo indexInputMethod;
                try
                {
                    indexInputMethod = typeof(IndexInput).GetMethod(m.Name, m.GetParameters().Select(p=>p.ParameterType).ToArray());
                    if (indexInputMethod is null)
                        continue;
                    AssertTrue("Non-abstract method " + m.Name+ " is overridden", indexInputMethod.IsAbstract);
                }
                catch (Exception e)
                {
                    AssertTrue(e is NoSuchMethodException);
                }
            }
        }
    }

    public virtual void TestUnwrap()
    {
        Lucene.Store.Directory dir = FSDirectory.Open(CreateTempDir());
        Lucene.Store.IndexOutput ignored = dir.CreateOutput("test", IOContext.DEFAULT);
        IndexInput indexInput = dir.OpenInput("test", IOContext.DEFAULT);
        FilterIndexInput filterIndexInput = new FilterIndexInput("wrapper of test", indexInput);
        AssertEquals(indexInput, filterIndexInput.GetDelegate());
        AssertEquals(indexInput, FilterIndexInput.Unwrap(filterIndexInput));
        ignored.Dispose();
        filterIndexInput.Dispose();
        dir.Dispose();
    }
}