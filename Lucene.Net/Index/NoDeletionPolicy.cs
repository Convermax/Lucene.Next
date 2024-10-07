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
public sealed class NoDeletionPolicy : IndexDeletionPolicy
{
    /// <summary>
    /// The single instance of this class.
    /// </summary>
    public static readonly IndexDeletionPolicy INSTANCE = new NoDeletionPolicy();
    private NoDeletionPolicy()
    {
    }

    public override void OnCommit(IReadOnlyList<IndexCommit> commits)
    {
    }

    public override void OnInit(IReadOnlyList<IndexCommit> commits)
    {
    }
}