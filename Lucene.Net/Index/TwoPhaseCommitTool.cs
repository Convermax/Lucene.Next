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

namespace Org.Apache.Lucene.Index;
public sealed class TwoPhaseCommitTool
{
    /// <summary>
    /// No instance
    /// </summary>
    private TwoPhaseCommitTool()
    {
    }

    /// <summary>
    /// Thrown by {@link TwoPhaseCommitTool#execute(TwoPhaseCommit...)} when an object fails to
    /// prepareCommit().
    /// </summary>
    public class PrepareCommitFailException : System.IO.IOException
    {
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public PrepareCommitFailException(Exception cause, TwoPhaseCommit obj) : base("prepareCommit() failed on " + obj, cause)
        {
        }
    }

    /// <summary>
    /// Thrown by {@link TwoPhaseCommitTool#execute(TwoPhaseCommit...)} when an object fails to
    /// commit().
    /// </summary>
    public class CommitFailException : System.IO.IOException
    {
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public CommitFailException(Exception cause, TwoPhaseCommit obj) : base("commit() failed on " + obj, cause)
        {
        }
    }

    /// <summary>
    /// rollback all objects, discarding any exceptions that occur.
    /// </summary>
    private static void Rollback(params TwoPhaseCommit[] objects)
    {
        foreach (TwoPhaseCommit tpc in objects)
        {
            // ignore any exception that occurs during rollback - we want to ensure
            // all objects are rolled-back.
            if (tpc != null)
            {
                try
                {
                    tpc.Rollback();
                }
                catch (Exception t)
                {
                }
            }
        }
    }

    /// <summary>
    /// Executes a 2-phase commit algorithm by first {@link TwoPhaseCommit#prepareCommit()} all objects
    /// and only if all succeed, it proceeds with {@link TwoPhaseCommit#commit()}. If any of the
    /// objects fail on either the preparation or actual commit, it terminates and {@link
    /// TwoPhaseCommit#rollback()} all of them.
    /// 
    /// <p><b>NOTE:</b> it may happen that an object fails to commit, after few have already
    /// successfully committed. This tool will still issue a rollback instruction on them as well, but
    /// depending on the implementation, it may not have any effect.
    /// 
    /// <p><b>NOTE:</b> if any of the objects are {@code null}, this method simply skips over them.
    /// </summary>
    /// <exception cref = "PrepareCommitFailException">if any of the objects fail to {@link
    ///     TwoPhaseCommit#prepareCommit()}</exception>
    /// <exception cref = "CommitFailException">if any of the objects fail to {@link TwoPhaseCommit#commit()}</exception>
    public static void Execute(params TwoPhaseCommit[] objects)
    {
        TwoPhaseCommit tpc = null;
        try
        {
            // first, all should successfully prepareCommit()
            for (int i = 0; i < objects.Length; i++)
            {
                tpc = objects[i];
                if (tpc != null)
                {
                    tpc.PrepareCommit();
                }
            }
        }
        catch (Exception t)
        {
            // first object that fails results in rollback all of them and
            // throwing an exception.
            Rollback(objects);
            throw new PrepareCommitFailException(t, tpc);
        }

        // If all successfully prepareCommit(), attempt the actual commit()
        try
        {
            for (int i = 0; i < objects.Length; i++)
            {
                tpc = objects[i];
                if (tpc != null)
                {
                    tpc.Commit();
                }
            }
        }
        catch (Exception t)
        {
            // first object that fails results in rollback all of them and
            // throwing an exception.
            Rollback(objects);
            throw new CommitFailException(t, tpc);
        }
    }
}