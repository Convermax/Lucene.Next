using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Search;
public class TestFilterWeight : LuceneTestCase
{
    public virtual void TestDeclaredMethodsOverridden()
    {
        Type subClass = typeof(FilterWeight);
        ImplTestDeclaredMethodsOverridden(subClass.GetSuperclass(), subClass);
    }

    private void ImplTestDeclaredMethodsOverridden(Type superClass, Type subClass)
    {
        foreach (Method superClassMethod in superClass.GetDeclaredMethods())
        {
            int modifiers = superClassMethod.GetModifiers();
            if (Modifier.IsFinal(modifiers))
                continue;
            if (Modifier.IsStatic(modifiers))
                continue;
            if (Arrays.AsList("bulkScorer", "count").Contains(superClassMethod.GetName()))
            {
                try
                {
                    Method subClassMethod = subClass.GetDeclaredMethod(superClassMethod.GetName(), superClassMethod.GetParameterTypes());
                    Fail(subClass + " must not override\n'" + superClassMethod + "'" + " but it does override\n'" + subClassMethod + "'");
                }
                catch (NoSuchMethodException e)
                {
                    /* FilterWeight must not override the bulkScorer method
                     * since as of July 2016 not all deriving classes use the
                     * {code}return in.bulkScorer(content);{code}
                     * implementation that FilterWeight.bulkScorer would use.
                     */
                    continue;
                }
            }

            try
            {
                Method subClassMethod = subClass.GetDeclaredMethod(superClassMethod.GetName(), superClassMethod.GetParameterTypes());
                AssertEquals("getReturnType() difference", superClassMethod.GetReturnType(), subClassMethod.GetReturnType());
            }
            catch (NoSuchMethodException e)
            {
                Fail(subClass + " needs to override '" + superClassMethod + "'");
            }
        }
    }
}