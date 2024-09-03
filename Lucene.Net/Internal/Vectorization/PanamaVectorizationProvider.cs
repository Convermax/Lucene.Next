using Org.Apache.Lucene.Codecs.Hnsw;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Internal.Vectorization;
internal sealed class PanamaVectorizationProvider : VectorizationProvider
{
    private readonly VectorUtilSupport vectorUtilSupport;
    // Extracted to a method to be able to apply the SuppressForbidden annotation
    private static T DoPrivileged<T>(PrivilegedAction<T> action)
    {
        return AccessController.DoPrivileged(action);
    }

    internal PanamaVectorizationProvider()
    {
        // hack to work around for JDK-8309727:
        try
        {
            DoPrivileged((() => FloatVector.FromArray(FloatVector.SPECIES_PREFERRED, new float[FloatVector.SPECIES_PREFERRED.Length()], 0)));
        }
        catch (SecurityException se)
        {
            throw new NotSupportedException("We hit initialization failure described in JDK-8309727: " + se);
        }

        if (PanamaVectorUtilSupport.VECTOR_BITSIZE < 128)
        {
            throw new NotSupportedException("Vector bit size is less than 128: " + PanamaVectorUtilSupport.VECTOR_BITSIZE);
        }

        this.vectorUtilSupport = new PanamaVectorUtilSupport();
        var log = Logger.GetLogger(GetType().GetName());
        log.Info(String.Format(Locale.ENGLISH, "Java vector incubator API enabled; uses preferredBitSize=%d%s%s", PanamaVectorUtilSupport.VECTOR_BITSIZE, Constants.HAS_FAST_VECTOR_FMA ? "; FMA enabled" : "", PanamaVectorUtilSupport.HAS_FAST_INTEGER_VECTORS ? "" : "; floating-point vectors only"));
    }

    public override VectorUtilSupport GetVectorUtilSupport()
    {
        return vectorUtilSupport;
    }

    public override FlatVectorsScorer GetLucene99FlatVectorsScorer()
    {
        return Lucene99MemorySegmentFlatVectorsScorer.INSTANCE;
    }
}