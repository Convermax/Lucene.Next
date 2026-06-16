using Lucene.Tests.Util;
using Lucene.Util.Hnsw;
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

namespace Lucene.Codecs.Hnsw;
public class TestPrefetchableFlatVectorScorer : LuceneTestCase
{
    public virtual void TestDeclaredMethodsOverridden()
    {
        ImplTestDeclaredMethodsOverridden(typeof(FlatVectorsScorer), typeof(PrefetchableFlatVectorScorer));
        ImplTestDeclaredMethodsOverridden(typeof(RandomVectorScorerSupplier), typeof(PrefetchableFlatVectorScorer.PrefetchableRandomVectorScorerSupplier));
        ImplTestDeclaredMethodsOverridden(typeof(PrefetchableFlatVectorScorer.PrefetchableRandomVectorScorer).GetSuperclass(), typeof(PrefetchableFlatVectorScorer.PrefetchableRandomVectorScorer));
        ImplTestDeclaredMethodsOverridden(typeof(PrefetchableFlatVectorScorer.PrefetchableUpdatableRandomVectorScorer).GetSuperclass(), typeof(PrefetchableFlatVectorScorer.PrefetchableUpdatableRandomVectorScorer));
    }

    private void ImplTestDeclaredMethodsOverridden(Type interfaceClass, Type implClass)
    {
        foreach (Method superClassMethod in interfaceClass.GetDeclaredMethods())
        {
            int modifiers = superClassMethod.GetModifiers();
            if (Modifier.IsFinal(modifiers))
                continue;
            if (Modifier.IsStatic(modifiers))
                continue;
            try
            {
                Method subClassMethod = implClass.GetDeclaredMethod(superClassMethod.GetName(), superClassMethod.GetParameterTypes());
                AssertEquals("getReturnType() difference", superClassMethod.GetReturnType(), subClassMethod.GetReturnType());
            }
            catch (NoSuchMethodException _)
            {
                Fail(implClass + " needs to override '" + superClassMethod + "'");
            }
        }
    }
}