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