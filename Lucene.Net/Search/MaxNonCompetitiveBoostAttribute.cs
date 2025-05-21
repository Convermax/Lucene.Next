using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Search;
public interface MaxNonCompetitiveBoostAttribute : Org.Apache.Lucene.Util.Attribute
{
    /// <summary>
    /// This is the maximum boost that would not be competitive.
    /// </summary>
    void SetMaxNonCompetitiveBoost(float maxNonCompetitiveBoost);
    /// <summary>
    /// This is the maximum boost that would not be competitive. Default is negative infinity, which
    /// means every term is competitive.
    /// </summary>
    float GetMaxNonCompetitiveBoost();
    /// <summary>
    /// This is the term or <code>null</code> of the term that triggered the boost change.
    /// </summary>
    void SetCompetitiveTerm(BytesRef competitiveTerm);
    /// <summary>
    /// This is the term or <code>null</code> of the term that triggered the boost change. Default is
    /// <code>null</code>, which means every term is competitoive.
    /// </summary>
    BytesRef GetCompetitiveTerm();
}