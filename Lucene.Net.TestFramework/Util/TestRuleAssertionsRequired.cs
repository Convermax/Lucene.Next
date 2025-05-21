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
public class TestRuleAssertionsRequired : TestRule
{
    public virtual Statement Apply(Statement @base, Description description)
    {
        return new AnonymousStatement(@base);
    }

    private sealed class AnonymousStatement : Statement
    {
        public void Evaluate()
        {
            try
            {
                // Make sure -ea matches -Dtests.asserts, to catch accidental mis-use:
                if (LuceneTestCase.assertsAreEnabled != LuceneTestCase.TEST_ASSERTS_ENABLED)
                {
                    string msg = "Assertions mismatch: ";
                    if (LuceneTestCase.assertsAreEnabled)
                    {
                        msg += "-ea was specified";
                    }
                    else
                    {
                        msg += "-ea was not specified";
                    }

                    if (LuceneTestCase.TEST_ASSERTS_ENABLED)
                    {
                        msg += " but -Dtests.asserts=true";
                    }
                    else
                    {
                        msg += " but -Dtests.asserts=false";
                    }

                    System.err.Println(msg);
                    throw new Exception(msg);
                }
            }
            catch (InvalidOperationException e)
            {
            }

            @base.Evaluate();
        }

        private readonly Statement @base;
        public AnonymousStatement(Statement @base)
        {
            this.@base = @base;
        }
    }
}