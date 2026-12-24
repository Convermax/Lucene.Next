using System.Reflection;
using J2N;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestFilterWeight : LuceneTestCase
{
    public virtual void TestDeclaredMethodsOverridden()
    {
        Type subClass = typeof(FilterWeight);
        ImplTestDeclaredMethodsOverridden(subClass.GetSuperclass(), subClass);
    }

    private void ImplTestDeclaredMethodsOverridden(Type superClass, Type subClass)
    {
        foreach (MethodInfo superClassMethod in superClass.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
        {
            if (!superClassMethod.IsVirtual || superClassMethod.IsFinal)
                continue;
            if (superClassMethod.IsStatic)
                continue;
            MethodInfo subClassMethod = subClass.GetMethod(superClassMethod.Name, BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, superClassMethod.GetParameters().Select(p => p.ParameterType).ToArray(), null);
            if (subClassMethod == null)
            {
                Fail(subClass + " needs to override '" + superClassMethod + "'");
                continue;
            }

            AssertEquals("getReturnType() difference", superClassMethod.ReturnType, subClassMethod.ReturnType);
        }
    }
}
