using Lucene.Tests.Util;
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
        foreach (Method superClassMethod in superClass.GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
        {
            int modifiers = superClassMethod.GetModifiers();
            if (Modifier.IsFinal(modifiers))
                continue;
            if (Modifier.IsStatic(modifiers))
                continue;
            try
            {
                Method subClassMethod = subClass.GetDeclaredMethod(superClassMethod.GetName(), superClassMethod.GetParameterTypes());
                AssertEquals("getReturnType() difference", superClassMethod.GetReturnType(), subClassMethod.GetReturnType());
            }
            catch (NoSuchMethodException _)
            {
                Fail(subClass + " needs to override '" + superClassMethod + "'");
            }
        }
    }
}