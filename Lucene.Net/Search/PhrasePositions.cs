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

namespace Lucene.Search;
internal sealed class PhrasePositions
{
    // position in doc
    internal int position;
    // remaining pos in this doc
    internal int count;
    // position in phrase
    internal int offset;
    // unique across all PhrasePositions instances
    internal readonly int ord;
    // stream of docs & positions
    internal readonly PostingsEnum postings;
    // used to make lists
    internal PhrasePositions next;
    // >=0 indicates that this is a repeating PP
    internal int rptGroup = -1;
    // index in the rptGroup
    internal int rptInd;
    // for repetitions initialization
    internal readonly Term[] terms;
    // cached frequency for the current document
    internal int freq;
    internal PhrasePositions(PostingsEnum postings, int o, int ord, Term[] terms)
    {
        this.postings = postings;
        offset = o;
        this.ord = ord;
        this.terms = terms;
    }

    internal void FirstPosition()
    {
        // use cached frequency
        count = freq;
        NextPosition();
    }

    /// <summary>
    /// Go to next location of this term current document, and set <code>position</code> as <code>
    /// location - offset</code>, so that a matching exact phrase is easily identified when all
    /// PhrasePositions have exactly the same <code>position</code>.
    /// </summary>
    internal bool NextPosition()
    {
        if (count-- > 0)
        {
            // read subsequent pos's
            position = postings.NextPosition() - offset;
            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// for debug purposes
    /// </summary>
    public override string ToString()
    {
        string s = "o:" + offset + " p:" + position + " c:" + count;
        if (rptGroup >= 0)
        {
            s += " rpt:" + rptGroup + ",i" + rptInd;
        }

        return s;
    }
}