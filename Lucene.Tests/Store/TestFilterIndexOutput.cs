using System.Reflection;

namespace Lucene.Store;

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
        foreach (MethodInfo m in typeof(FilterIndexOutput).GetMethods())
        {
            if (m.DeclaringType == typeof(FilterIndexOutput))
            {
                // verify that only abstract methods are overridden
                MethodInfo indexOutputMethod = typeof(Lucene.Store.IndexOutput).GetMethod(m.Name, m.GetParameters().Select(p => p.ParameterType).ToArray());
                if (indexOutputMethod != null)
                {
                    AssertTrue("Non-abstract method " + m.Name + " is overridden", indexOutputMethod.IsAbstract);
                }
            }
        }
    }

    public virtual void TestUnwrap()
    {
        Lucene.Store.Directory dir = FSDirectory.Open(CreateTempDir());
        Lucene.Store.IndexOutput output = dir.CreateOutput("test", IOContext.DEFAULT);
        FilterIndexOutput filterIndexOutput = new FilterIndexOutput("wrapper of test", "FilterDirectory{test}", output);
        AssertEquals(output, filterIndexOutput.GetDelegate());
        AssertEquals(output, FilterIndexOutput.Unwrap(filterIndexOutput));
        filterIndexOutput.Dispose();
        dir.Dispose();
    }
}
