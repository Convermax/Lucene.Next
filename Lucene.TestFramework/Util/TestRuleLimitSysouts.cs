using static Lucene.Tests.Util.LuceneTestCase;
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
public class TestRuleLimitSysouts : TestRuleAdapter
{
    private const long KB = 1024;
    private const long MB = KB * 1024;
    private const long GB = MB * 1024;
    /// <summary>
    /// Max limit of bytes printed to either {@link System#out} or {@link System#err}. This limit is
    /// enforced per-class (suite).
    /// </summary>
    public const long DEFAULT_LIMIT = 8 * KB;
    /// <summary>
    /// Max hard limit of sysout bytes.
    /// </summary>
    public const long DEFAULT_HARD_LIMIT = 2 * GB;
    /// <summary>
    /// Maximum limit allowed for {@link Limit#bytes()} before sysout check suppression is suggested.
    /// </summary>
    public static readonly int MAX_LIMIT = 1 * 1024 * 1024;
    /// <summary>
    /// An annotation specifying the limit of bytes per class.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public class LimitAttribute : System.Attribute
    {
        public long bytes { get; private init; }
        public long hardLimit { get; private init; }

        public LimitAttribute(long bytes, long hardLimit = DEFAULT_HARD_LIMIT)
        {
            this.bytes = bytes;
            this.hardLimit = hardLimit;
        }
    }

    private static readonly AtomicInt64 bytesWritten = new AtomicInt64();
    private static readonly System.IO.TextWriter capturedSystemOut;
    private static readonly DelegateStream delegateErrStream;
    private static readonly System.IO.TextWriter capturedSystemErr;
    private static readonly AtomicInt64 hardLimit;
    /*
     * We capture system output and error streams as early as possible because certain components
     * (like the Java logging system) steal these references and never refresh them.
     *
     * <p>Also, for this exact reason, we cannot change delegate streams for every suite. This isn't
     * as elegant as it should be, but there's no workaround for this.
     */
    static TestRuleLimitSysouts()
    {
        System.IO.Stream sout = Console.OpenStandardOutput();
        System.IO.Stream serr = Console.OpenStandardError();
        sout.Flush();
        serr.Flush();
        hardLimit = new AtomicInt64(int.MaxValue);
        LimitPredicate limitCheck = ((before, after) =>
        {
            long limit = hardLimit.Get();
            if (after > limit)
            {
                if (before < limit)
                {
                    // Crossing the boundary. Write directly to stderr.
                    serr.Println("\nNOTE: Hard limit on sysout exceeded, further output truncated.\n");
                    serr.Flush();
                }

                throw new System.IO.IOException("Hard limit on sysout exceeded.");
            }
        });
        Encoding csn = Encoding.Default;
        try
        {
            delegateOutStream = new DelegateStream(Stream.Null, bytesWritten, limitCheck);
            var writer = new System.IO.StreamWriter(delegateOutStream, csn);
            writer.AutoFlush = true;
            capturedSystemOut = TextWriter.Synchronized(writer);

            delegateErrStream = new DelegateStream(serr, bytesWritten, limitCheck);
            var errWriter = new System.IO.StreamWriter(delegateErrStream, csn);
            errWriter.AutoFlush = true;
            capturedSystemErr = TextWriter.Synchronized(errWriter);
        }
        catch (UnsupportedEncodingException e)
        {
            throw new System.IO.IOException(nameof(UnsupportedEncodingException), e);
        }

        DummySystem.SetOut(capturedSystemOut);
        DummySystem.SetErr(capturedSystemErr);
    }

    /// <summary>
    /// Test failures from any tests or rules before.
    /// </summary>
    private readonly SuiteFailureState failureMarker;
    public interface LimitPredicate
    {
        void Check(long before, long after);
    }

    /// <summary>
    /// Tracks the number of bytes written to an underlying stream by incrementing an {@link
    /// AtomicInteger}.
    /// </summary>
    internal sealed class DelegateStream : System.IO.Stream, IDisposable
    {
        private readonly System.IO.Stream @delegate;
        private readonly LimitPredicate limitPredicate;
        private readonly AtomicInt64 bytesCounter;
        private StringBuilder sb = new StringBuilder();
        private ITestOutputHelper testOutput;

        public DelegateStream(System.IO.Stream @delegate, AtomicInt64 bytesCounter, LimitPredicate limitPredicate)
        {
            this.@delegate = @delegate;
            this.bytesCounter = bytesCounter;
            this.limitPredicate = limitPredicate;
        }

        public void Write(byte[] b)
        {
            if(testOutput is not null)
            {
                testOutput.Write(Encoding.UTF8.GetString(b));
            }
            else
            {
                sb.Append(Encoding.UTF8.GetString(b));
            }
            this.Write(b, 0, b.Length);
        }

        public override void Write(byte[] b, int off, int len)
        {
            if (len > 0)
            {
                CheckLimit(len);
            }
            if (testOutput is not null)
            {
                testOutput.Write(Encoding.UTF8.GetString(b, off, len));
            }
            else
            {
                sb.Append(Encoding.UTF8.GetString(b, off, len));
            }
            @delegate.Write(b, off, len);
        }

        public void Write(int b)
        {
            CheckLimit(1);
            if (testOutput is not null)
            {
                testOutput.Write(b.ToString());
            }
            else
            {
                sb.Append(b);
            }
            @delegate.Write(b);
        }

        public override void Flush()
        {
            @delegate.Flush();
        }

        public void Dispose()
        {
            @delegate.Dispose();
        }

        private void CheckLimit(int bytes)
        {
            long after = bytesCounter.AddAndGet(bytes);
            long before = after - bytes;
            limitPredicate(before, after);
        }

        public override long Position
        {
            set
            {
                return @delegate.Position;
            }
        }

        public override bool CanRead
        {
            get
            {
                return @delegate.Length;
            }
            set
            {
                throw new NotImplementedException();
            }
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotImplementedException();
        }

        public override long Position
        {
            get
            {
                return @delegate.Position;
            }
            set
            {
                throw new NotImplementedException();
            }
        }

        public override long Seek(long offset, System.IO.SeekOrigin origin)
        {
            throw new NotImplementedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotImplementedException();
        }

        public override bool CanWrite
        {
            get
            {
                return @delegate.CanSeek;
            }
        }

        public override bool CanSeek
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public override long Length
        {
            set
            {
                throw new NotImplementedException();
            }
        }

        public override long Seek(long offset, System.IO.SeekOrigin origin)
        {
            throw new NotImplementedException();
        }

        public override void SetLength(long value)
        {
            throw new NotImplementedException();
        }

        public void AttachTestCapture(ITestOutputHelper testOutput)
        {
            this.testOutput = testOutput;
            if (testOutput is not null)
            {
                testOutput.Write(sb.ToString());
            }
            else
            {
                sb.Clear();
            }
        }
    }

    public TestRuleLimitSysouts(SuiteFailureState failureMarker)
    {
        this.failureMarker = failureMarker;
    }

    /// <summary>
    /// </summary>
    public virtual void Before()
    {
        if (IsEnforced())
        {
            CheckCaptureStreams();
        }

        ResetCaptureState();
        ApplyClassAnnotations();
    }

    private void ApplyClassAnnotations()
    {
        Type target = RandomizedTest.GetContext().GetTargetClass();
        if (target.IsAnnotationPresent(typeof(LimitAttribute)))
        {
            LimitAttribute limitAnn = target.GetAnnotation<LimitAttribute>(typeof(LimitAttribute));
            long bytes = limitAnn.bytes;
            if (bytes < 0 || bytes > MAX_LIMIT)
            {
                throw new InvalidOperationException("This sysout limit is very high: " + bytes + ". Did you want to use " + "@" + typeof(LuceneTestCase.SuppressSysoutChecksAttribute).GetName() + " annotation to " + "avoid sysout checks entirely (this is discouraged)?");
            }

            hardLimit.Set(limitAnn.hardLimit);
        }
    }

    /// <summary>
    /// Ensures {@link System#out} and {@link System#err} point to delegate streams.
    /// </summary>
    public static void CheckCaptureStreams()
    {
        // Make sure we still hold the right references to wrapper streams.
        if (DummySystem.@out != capturedSystemOut)
        {
            throw new InvalidOperationException("Something has changed System.out to: " + DummySystem.@out.GetType().GetName());
        }

        if (DummySystem.err != capturedSystemErr)
        {
            throw new InvalidOperationException("Something has changed DummySystem.err to: " + DummySystem.err.GetType().GetName());
        }
    }

    protected virtual bool IsEnforced()
    {
        Type target = RandomizedTest.GetContext().GetTargetClass();
        if (LuceneTestCase.VERBOSE || LuceneTestCase.INFOSTREAM || target.IsAnnotationPresent(typeof(MonsterAttribute)) || target.IsAnnotationPresent(typeof(SuppressSysoutChecks)))
        {
            return false;
        }

        if (!target.IsAnnotationPresent(typeof(LimitAttribute)))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// We're only interested in failing the suite if it was successful (otherwise just propagate the
    /// original problem and don't bother doing anything else).
    /// </summary>
    public virtual void AfterIfSuccessful()
    {
        if (IsEnforced())
        {
            CheckCaptureStreams();
            // Flush any buffers.
            capturedSystemOut.Flush();
            capturedSystemErr.Flush();
            // Check for offenders, but only if everything was successful so far.
            LimitAttribute ann = RandomizedTest.GetContext().GetTargetClass().GetAnnotation<LimitAttribute>(typeof(LimitAttribute));
            long limit = ann.bytes;
            long hardLimit = ann.hardLimit;
            long written = bytesWritten.Get();
            if (written >= limit && failureMarker.WasSuccessful())
            {
                throw new InvalidOperationException(String.Format(Locale.ENGLISH, "The test or suite printed %d bytes to stdout and stderr," + " even though the limit was set to %d bytes.%s Increase the limit with @%s, ignore it completely" + " with @%s or run with -Dtests.verbose=true", written, limit, written <= hardLimit ? "" : "Hard limit was enforced so output is truncated.", typeof(LimitAttribute).GetSimpleName(), typeof(SuppressSysoutChecks).GetSimpleName()));
            }
        }
    }

    public virtual void AfterAlways()
    {
        ResetCaptureState();
    }

    private static void ResetCaptureState()
    {
        capturedSystemOut.Flush();
        capturedSystemErr.Flush();
        bytesWritten.Set(0);
        hardLimit.Set(int.MaxValue);
    }

    public static void AttachTestCapture(ITestOutputHelper testOutput)
    {
        delegateOutStream.AttachTestCapture(testOutput);
        delegateErrStream.AttachTestCapture(testOutput);
    }

    internal static void DetachTestCapture()
    {
        delegateOutStream.AttachTestCapture(null);
        delegateErrStream.AttachTestCapture(null);
        ResetCaptureState();
    }
}