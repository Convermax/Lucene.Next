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
public interface TwoPhaseCommit
{
    /// <summary>
    /// The first stage of a 2-phase commit. Implementations should do as much work as possible in this
    /// method, but avoid actual committing changes. If the 2-phase commit fails, {@link #rollback()}
    /// is called to discard all changes since last successful commit.
    /// </summary>
    long PrepareCommit();
    /// <summary>
    /// The second phase of a 2-phase commit. Implementations should ideally do very little work in
    /// this method (following {@link #prepareCommit()}, and after it returns, the caller can assume
    /// that the changes were successfully committed to the underlying storage.
    /// </summary>
    long Commit();
    /// <summary>
    /// Discards any changes that have occurred since the last commit. In a 2-phase commit algorithm,
    /// where one of the objects failed to {@link #commit()} or {@link #prepareCommit()}, this method
    /// is used to roll all other objects back to their previous state.
    /// </summary>
    void Rollback();
}