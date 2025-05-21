using Org.Apache.Lucene.Search;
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
public abstract class DocValuesSkipper
{
    /// <summary>
    /// Advance this skipper so that all levels contain the next document on or after {@code target}.
    /// 
    /// <p><b>NOTE</b>: The behavior is undefined if {@code target} is less than or equal to {@code
    /// maxDocID(0)}.
    /// 
    /// <p><b>NOTE</b>: {@code minDocID(0)} may return a doc ID that is greater than {@code target} if
    /// the target document doesn't have a value.
    /// </summary>
    public abstract void Advance(int target);
    /// <summary>
    /// Return the number of levels. This number may change when moving to a different interval.
    /// </summary>
    public abstract int NumLevels();
    /// <summary>
    /// Return the minimum doc ID of the interval on the given level, inclusive. This returns {@code
    /// -1} if {@link #advance(int)} has not been called yet and {@link DocIdSetIterator#NO_MORE_DOCS}
    /// if the iterator is exhausted. This method is non-increasing when {@code level} increases. Said
    /// otherwise {@code minDocID(level+1) <  =  minDocId ( level ) } . 
    /// </summary>
    public abstract int MinDocID(int level);
    /// <summary>
    /// Return the maximum doc ID of the interval on the given level, inclusive. This returns {@code
    /// -1} if {@link #advance(int)} has not been called yet and {@link DocIdSetIterator#NO_MORE_DOCS}
    /// if the iterator is exhausted. This method is non-decreasing when {@code level} decreases. Said
    /// otherwise {@code maxDocID(level+1) >= maxDocId(level)}.
    /// </summary>
    public abstract int MaxDocID(int level);
    /// <summary>
    /// Return the minimum value of the interval at the given level, inclusive.
    /// 
    /// <p><b>NOTE</b>: It is only guaranteed that values in this interval are greater than or equal
    /// the returned value. There is no guarantee that one document actually has this value.
    /// </summary>
    public abstract long MinValue(int level);
    /// <summary>
    /// Return the maximum value of the interval at the given level, inclusive.
    /// 
    /// <p><b>NOTE</b>: It is only guaranteed that values in this interval are less than or equal the
    /// returned value. There is no guarantee that one document actually has this value.
    /// </summary>
    public abstract long MaxValue(int level);
    /// <summary>
    /// Return the number of documents that have a value in the interval associated with the given
    /// level.
    /// </summary>
    public abstract int DocCount(int level);
    /// <summary>
    /// Return the global minimum value.
    /// 
    /// <p><b>NOTE</b>: It is only guaranteed that values are greater than or equal the returned value.
    /// There is no guarantee that one document actually has this value.
    /// </summary>
    public abstract long MinValue();
    /// <summary>
    /// Return the global maximum value.
    /// 
    /// <p><b>NOTE</b>: It is only guaranteed that values are less than or equal the returned value.
    /// There is no guarantee that one document actually has this value.
    /// </summary>
    public abstract long MaxValue();
    /// <summary>
    /// Return the global number of documents with a value for the field.
    /// </summary>
    public abstract int DocCount();
    /// <summary>
    /// Advance this skipper so that all levels intersects the range given by {@code minValue} and
    /// {@code maxValue}. If there are no intersecting levels, the skipper is exhausted.
    /// </summary>
    public void Advance(long minValue, long maxValue)
    {
        if (MinDocID(0) == -1)
        {
            // #advance has not been called yet
            Advance(0);
        }

        // check if the current interval intersects the provided range
        while (MinDocID(0) != DocIdSetIterator.NO_MORE_DOCS && ((MinValue(0) > maxValue || MaxValue(0) < minValue)))
        {
            int maxDocID = MaxDocID(0);
            int nextLevel = 1;
            // check if the next levels intersects to skip as many docs as possible
            while (nextLevel < NumLevels() && (MinValue(nextLevel) > maxValue || MaxValue(nextLevel) < minValue))
            {
                maxDocID = MaxDocID(nextLevel);
                nextLevel++;
            }

            Advance(maxDocID + 1);
        }
    }
}