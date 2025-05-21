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

namespace Org.Apache.Lucene.Store;
public class TestFilterIndexOutput : BaseDataOutputTestCase<FilterIndexOutput>
{
    protected override FilterIndexOutput NewInstance()
    {
        return new FilterIndexOutput("test", "test", new ByteBuffersIndexOutput(ByteBuffersDataOutput.NewResettableInstance(), "test", "test"));
    }

    protected override byte[] ToBytes(FilterIndexOutput instance)
    {
        return ((ByteBuffersIndexOutput)(instance.@out)).ToArrayCopy();
    }

    public virtual void TestOverrides()
    {
        foreach (Method m in typeof(FilterIndexOutput).GetMethods())
        {
            if (m.GetDeclaringClass() == typeof(FilterIndexOutput))
            {
                // verify that only abstract methods are overridden
                Method indexOutputMethod;
                try
                {
                    indexOutputMethod = typeof(Org.Apache.Lucene.Store.IndexOutput).GetMethod(m.GetName(), m.GetParameterTypes());
                    AssertTrue("Non-abstract method " + m.GetName() + " is overridden", Modifier.IsAbstract(indexOutputMethod.GetModifiers()));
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
        Org.Apache.Lucene.Store.Directory dir = FSDirectory.Open(CreateTempDir());
        Org.Apache.Lucene.Store.IndexOutput output = dir.CreateOutput("test", IOContext.DEFAULT);
        FilterIndexOutput filterIndexOutput = new FilterIndexOutput("wrapper of test", "FilterDirectory{test}", output);
        AssertEquals(output, filterIndexOutput.GetDelegate());
        AssertEquals(output, FilterIndexOutput.Unwrap(filterIndexOutput));
        filterIndexOutput.Dispose();
        dir.Dispose();
    }
}