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

namespace Lucene.Index;
public class KeepLastNCommitsDeletionPolicy : IndexDeletionPolicy
{
    private readonly int numCommitsToKeep;
    /// <summary>
    /// Constructor that sets the number of commits to keep.
    /// </summary>
    /// <param name = "numCommitsToKeep">the number of most recent commits to retain</param>
    /// <exception cref = "IllegalArgumentException">if numCommitsToKeep is not positive</exception>
    public KeepLastNCommitsDeletionPolicy(int numCommitsToKeep)
    {
        if (numCommitsToKeep <= 0)
        {
            throw new ArgumentException("number of recent commits to keep must be positive");
        }

        this.numCommitsToKeep = numCommitsToKeep;
    }

    public override void OnInit(IReadOnlyList<IndexCommit> commits)
    {
        OnCommit(commits);
    }

    /// <summary>
    /// Deletes all but the last N commits.
    /// </summary>
    public override void OnCommit(IReadOnlyList<IndexCommit> commits)
    {
        // The commits list is already sorted from oldest to newest
        int size = commits.Count;
        for (int i = 0; i < size - numCommitsToKeep; i++)
        {
            commits[i].Delete();
        }
    }
}