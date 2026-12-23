using Lucene.Index;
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

namespace Lucene.Codecs;
public class BlockTermState : OrdTermState
{
    /// <summary>
    /// how many docs have this term
    /// </summary>
    public int docFreq;
    /// <summary>
    /// total number of occurrences of this term
    /// </summary>
    public long totalTermFreq;
    /// <summary>
    /// the term's ord in the current block
    /// </summary>
    public int termBlockOrd;
    /// <summary>
    /// fp into the terms dict primary file (_X.tim) that holds this term
    /// </summary>
     // TODO: update BTR to nuke this
    public long blockFilePointer;
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected BlockTermState()
    {
    }

    public override void CopyFrom(TermState _other)
    {
        if (Asserts.Enabled && !(_other is BlockTermState))
            throw new InvalidOperationException("can not copy from " + _other.GetType().GetName());
        BlockTermState other = (BlockTermState)(_other);
        base.CopyFrom(_other);
        docFreq = other.docFreq;
        totalTermFreq = other.totalTermFreq;
        termBlockOrd = other.termBlockOrd;
        blockFilePointer = other.blockFilePointer;
    }

    public override string ToString()
    {
        return "docFreq=" + docFreq + " totalTermFreq=" + totalTermFreq + " termBlockOrd=" + termBlockOrd + " blockFP=" + blockFilePointer;
    }
}