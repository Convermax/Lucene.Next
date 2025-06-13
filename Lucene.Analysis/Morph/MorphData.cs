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

namespace Lucene.Analysis.Morph;
public interface MorphData
{
    /// <summary>
    /// Get left id of specified word
    /// </summary>
    /// <returns>left id</returns>
    int GetLeftId(int morphId);
    /// <summary>
    /// Get right id of specified word
    /// </summary>
    /// <returns>right id</returns>
    int GetRightId(int morphId);
    /// <summary>
    /// Get word cost of specified word
    /// </summary>
    /// <returns>word's cost</returns>
    int GetWordCost(int morphId);
}