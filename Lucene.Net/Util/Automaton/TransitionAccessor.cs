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

namespace Org.Apache.Lucene.Util.Automaton;
public interface TransitionAccessor
{
    /// <summary>
    /// Initialize the provided Transition to iterate through all transitions leaving the specified
    /// state. You must call {@link #getNextTransition} to get each transition. Returns the number of
    /// transitions leaving this state.
    /// </summary>
    int InitTransition(int state, Transition t);
    /// <summary>
    /// Iterate to the next transition after the provided one
    /// </summary>
    void GetNextTransition(Transition t);
    /// <summary>
    /// How many transitions this state has.
    /// </summary>
    int GetNumTransitions(int state);
    /// <summary>
    /// Fill the provided {@link Transition} with the index'th transition leaving the specified state.
    /// </summary>
    void GetTransition(int state, int index, Transition t);
}