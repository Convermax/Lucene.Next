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

namespace Org.Apache.Lucene.Tests.Util;
public sealed class LuceneJUnit3MethodProvider : TestMethodProvider
{
    public Collection<Method> GetTestMethods(Type suiteClass, ClassModel classModel)
    {
        Dictionary<Method, MethodModel> methods = classModel.GetMethods();
        List<Method> result = new List();
        foreach (MethodModel mm in methods.Values())
        {
            // Skip any methods that have overrieds/ shadows.
            if (mm.GetDown() != null)
                continue;
            Method m = mm.element;
            if (m.GetName().StartsWith("test") && Modifier.IsPublic(m.GetModifiers()) && !Modifier.IsStatic(m.GetModifiers()) && m.GetParameterTypes().length == 0)
            {
                result.Add(m);
            }
        }

        return result;
    }
}