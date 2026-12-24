using System.Reflection;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestFilterMergePolicy : LuceneTestCase
{
    public virtual void TestMethodsOverridden()
    {
        const BindingFlags declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        foreach (MethodInfo m in typeof(MergePolicy).GetMethods(declared))
        {
            if (!m.IsVirtual || m.IsFinal || m.IsPrivate)
                continue;
            MethodInfo subClassMethod = typeof(FilterMergePolicy).GetMethod(m.Name, declared, null, m.GetParameters().Select(p => p.ParameterType).ToArray(), null);
            if (subClassMethod == null)
            {
                Fail("FilterMergePolicy needs to override '" + m + "'");
            }
        }
    }
}
