using System.Reflection;
using Lucene.Tests.Util;

namespace Lucene.Queries.Spans;

public class TestFilterSpans : LuceneTestCase
{
    public virtual void TestOverrides()
    {
        // verify that all methods of Spans are overridden by FilterSpans,
        foreach (MethodInfo m in typeof(FilterSpans).GetMethods())
        {
            if (m.DeclaringType == typeof(Spans))
            {
                Fail("method " + m.Name + " not overridden!");
            }
        }
    }
}
