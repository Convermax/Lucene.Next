namespace Lucene.Index;

/// <summary>
/// A utility for executing 2-phase commit on several objects.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="TwoPhaseCommit"/>
public sealed class TwoPhaseCommitTool
{
    /// <summary>
    /// No instance
    /// </summary>
    private TwoPhaseCommitTool()
    {
    }

    /// <summary>
    /// Thrown by <see cref="TwoPhaseCommitTool.Execute(TwoPhaseCommit[])"/> when an object fails to
    /// prepareCommit().
    /// </summary>
    public class PrepareCommitFailException : IOException
    {
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public PrepareCommitFailException(Exception cause, TwoPhaseCommit obj) : base("prepareCommit() failed on " + obj, cause)
        {
        }
    }

    /// <summary>
    /// Thrown by <see cref="TwoPhaseCommitTool.Execute(TwoPhaseCommit[])"/> when an object fails to
    /// commit().
    /// </summary>
    public class CommitFailException : IOException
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
                catch (Exception)
                {
                }
            }
        }
    }

    /// <summary>
    /// <para>
    /// Executes a 2-phase commit algorithm by first <c>TwoPhaseCommit.PrepareCommit()</c> all objects
    /// and only if all succeed, it proceeds with <c>TwoPhaseCommit.Commit()</c>. If any of the
    /// objects fail on either the preparation or actual commit, it terminates and <c>TwoPhaseCommit.Rollback()</c> all of them.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> it may happen that an object fails to commit, after few have already
    /// successfully committed. This tool will still issue a rollback instruction on them as well, but
    /// depending on the implementation, it may not have any effect.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> if any of the objects are <c>null</c>, this method simply skips over them.
    /// </para>
    /// </summary>
    /// <exception cref="PrepareCommitFailException">if any of the objects fail to <c>TwoPhaseCommit.PrepareCommit()</c></exception>
    /// <exception cref="CommitFailException">if any of the objects fail to <c>TwoPhaseCommit.Commit()</c></exception>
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
