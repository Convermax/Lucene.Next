using Xunit.Sdk;

namespace Lucene.Tests.Util;

public class TestExpectThrows : LuceneTestCase
{
    private class HuperDuperException : IOException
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
        IOException returned = ExpectThrows<IOException>(typeof(IOException), (() =>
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
        XunitException caught = null;
        try
        {
            ExpectThrows<IOException>(typeof(IOException), (() =>
            {
                ran.GetAndSet(true);
            }));
            // NOTE: we don't use expectThrows to test expectThrows
            Fail("must not complete");
        }
        catch (XunitException ae)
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
        FailException caught = null;
        try
        {
            ExpectThrows<IOException>(typeof(IOException), (() =>
            {
                ran.GetAndSet(true);
                Fail("this failure should propagate");
            }));
            // NOTE: we don't use expectThrows to test expectThrows
            Fail("must not complete");
        }
        catch (FailException ae)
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
        TrueException caught = null;
        try
        {
            ExpectThrows<IOException>(typeof(IOException), (() =>
            {
                ran.GetAndSet(true);
                AssumeTrue("this assumption should propagate", false);
            }));
            // NOTE: we don't use expectThrows to test expectThrows
            Fail("must not complete");
        }
        catch (TrueException ave)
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
        FailException returned = null;
        try
        {
            returned = ExpectThrows<FailException>(typeof(FailException), (() =>
            {
                ran.GetAndSet(true);
                Fail("this failure should be returned, not propagated");
            }));
        }
        catch (FailException caught)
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
        TrueException returned = null;
        try
        {
            returned = ExpectThrows<TrueException>(typeof(TrueException), (() =>
            {
                ran.GetAndSet(true);
                AssumeTrue("this assumption should be returned, not propagated", false);
            }));
        }
        catch (TrueException caught)
        {
            // NOTE: we don't use expectThrows to test expectThrows
            AssertNull("An exception should not have been thrown", caught);
        }

        AssertTrue(ran.Get());
        AssertNotNull(returned);
        AssertEquals("this assumption should be returned, not propagated", returned.GetMessage());
    }
}
