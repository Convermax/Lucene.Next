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