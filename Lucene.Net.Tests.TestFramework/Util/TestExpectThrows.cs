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

namespace Lucene.Tests.Util;
public class TestExpectThrows : LuceneTestCase
{
    private class HuperDuperException : System.IO.IOException
    {
        public HuperDuperException()
        {
        }
    }

    /// <summary>
    /// Tests that {@link #expectThrows} behaves correctly when the Runnable throws (an instance of a
    /// subclass of) the expected Exception type: by returning that Exception.
    /// </summary>
    public virtual void TestPass()
    {
        AtomicBoolean ran = new AtomicBoolean(false);
        System.IO.IOException returned = ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            ran.GetAndSet(true);
            throw new HuperDuperException();
        }));
        AssertTrue(ran.Get());
        AssertNotNull(returned);
        AssertEquals(typeof(HuperDuperException), returned.GetType());
    }

    /// <summary>
    /// Tests that {@link #expectThrows} behaves correctly when the Runnable does not throw (an
    /// instance of a subclass of) the expected Exception type: by throwing an assertion to <code>FAIL
    /// </code> the test.
    /// </summary>
    public virtual void TestFail()
    {
        AtomicBoolean ran = new AtomicBoolean(false);
        InvalidOperationException caught = null;
        try
        {
            ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
            {
                ran.GetAndSet(true);
            }));
            // NOTE: we don't use expectThrows to test expectThrows
            Fail("must not complete");
        }
        catch (InvalidOperationException ae)
        {
            caught = ae;
        }

        AssertTrue(ran.Get());
        AssertNotNull(caught);
        AssertEquals("Expected exception IOException but no exception was thrown", caught.GetMessage());
    }

    /// <summary>
    /// Tests that {@link #expectThrows} behaves correctly when the Runnable contains an assertion that
    /// does not pass: by allowing that assertion to propagate and <code>FAIL</code> the test.
    /// </summary>
    public virtual void TestNestedFail()
    {
        AtomicBoolean ran = new AtomicBoolean(false);
        InvalidOperationException caught = null;
        try
        {
            ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
            {
                ran.GetAndSet(true);
                Fail("this failure should propagate");
            }));
            // NOTE: we don't use expectThrows to test expectThrows
            Fail("must not complete");
        }
        catch (InvalidOperationException ae)
        {
            caught = ae;
        }

        AssertTrue(ran.Get());
        AssertNotNull(caught);
        AssertEquals("this failure should propagate", caught.GetMessage());
    }

    /// <summary>
    /// Tests that {@link #expectThrows} behaves correctly when the Runnable contains an assumption
    /// that does not pass: by allowing that assumption to propagate and cause the test to <code>SKIP
    /// </code>.
    /// </summary>
    public virtual void TestNestedAssume()
    {
        AtomicBoolean ran = new AtomicBoolean(false);
        AssumptionViolatedException caught = null;
        try
        {
            ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
            {
                ran.GetAndSet(true);
                AssumeTrue("this assumption should propagate", false);
            }));
            // NOTE: we don't use expectThrows to test expectThrows
            Fail("must not complete");
        }
        catch (AssumptionViolatedException ave)
        {
            caught = ave;
        }

        AssertTrue(ran.Get());
        AssertNotNull(caught);
        AssertEquals("this assumption should propagate", caught.GetMessage());
    }

    /// <summary>
    /// Tests that {@link #expectThrows} behaves correctly when the Runnable contains an assertion that
    /// does not pass but the caller has explicitly said they expect an Exception of that type: by
    /// returning that assertion failure Exception.
    /// </summary>
    public virtual void TestExpectingNestedFail()
    {
        AtomicBoolean ran = new AtomicBoolean(false);
        InvalidOperationException returned = null;
        try
        {
            returned = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
            {
                ran.GetAndSet(true);
                Fail("this failure should be returned, not propagated");
            }));
        }
        catch (InvalidOperationException caught)
        {
            // NOTE: we don't use expectThrows to test expectThrows
            AssertNull("An exception should not have been thrown", caught);
        }

        AssertTrue(ran.Get());
        AssertNotNull(returned);
        AssertEquals("this failure should be returned, not propagated", returned.GetMessage());
    }

    /// <summary>
    /// Tests that {@link #expectThrows} behaves correctly when the Runnable contains an assumption
    /// that does not pass but the caller has explicitly said they expect an Exception of that type: by
    /// returning that assumption failure Exception.
    /// </summary>
    public virtual void TestExpectingNestedAssume()
    {
        AtomicBoolean ran = new AtomicBoolean(false);
        AssumptionViolatedException returned = null;
        try
        {
            returned = ExpectThrows<AssumptionViolatedException>(typeof(AssumptionViolatedException), (() =>
            {
                ran.GetAndSet(true);
                AssumeTrue("this assumption should be returned, not propagated", false);
            }));
        }
        catch (AssumptionViolatedException caught)
        {
            // NOTE: we don't use expectThrows to test expectThrows
            AssertNull("An exception should not have been thrown", caught);
        }

        AssertTrue(ran.Get());
        AssertNotNull(returned);
        AssertEquals("this assumption should be returned, not propagated", returned.GetMessage());
    }
}