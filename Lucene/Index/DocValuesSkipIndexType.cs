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
public enum DocValuesSkipIndexType
{
    NONE,
    RANGE
}

public static class DocValuesSkipIndexTypeUtils 
{ 
    public static bool IsCompatibleWith(this DocValuesSkipIndexType type, DocValuesType dvType)
    {
        switch (type)
        {
            case DocValuesSkipIndexType.NONE:
                return true;
            case DocValuesSkipIndexType.RANGE:
                return dvType == DocValuesType.NUMERIC || dvType == DocValuesType.SORTED_NUMERIC || dvType == DocValuesType.SORTED || dvType == DocValuesType.SORTED_SET;
            default:
                throw new NotImplementedException();

        }
    }
}
