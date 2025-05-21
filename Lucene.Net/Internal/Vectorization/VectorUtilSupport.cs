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

namespace Org.Apache.Lucene.Internal.Vectorization;
public interface VectorUtilSupport
{
    /// <summary>
    /// Calculates the dot product of the given float arrays.
    /// </summary>
    float DotProduct(float[] a, float[] b);
    /// <summary>
    /// Returns the cosine similarity between the two vectors.
    /// </summary>
    float Cosine(float[] v1, float[] v2);
    /// <summary>
    /// Returns the sum of squared differences of the two vectors.
    /// </summary>
    float SquareDistance(float[] a, float[] b);
    /// <summary>
    /// Returns the dot product computed over signed bytes.
    /// </summary>
    int DotProduct(byte[] a, byte[] b);
    /// <summary>
    /// Returns the dot product over the computed bytes, assuming the values are int4 encoded.
    /// </summary>
    int Int4DotProduct(byte[] a, bool apacked, byte[] b, bool bpacked);
    /// <summary>
    /// Returns the cosine similarity between the two byte vectors.
    /// </summary>
    float Cosine(byte[] a, byte[] b);
    /// <summary>
    /// Returns the sum of squared differences of the two byte vectors.
    /// </summary>
    int SquareDistance(byte[] a, byte[] b);
}