using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Index;
public record LeafMetaData(int createdVersionMajor, Org.Apache.Lucene.Util.Version minVersion, Sort sort, bool hasBlocks)
{
    /// <summary>
    /// Expert: Sole constructor. Public for use by custom {@link LeafReader} impls.
    /// </summary>
    public LeafMetaData()
    {
        if (createdVersionMajor > Version.LATEST.major)
        {
            throw new ArgumentException("createdVersionMajor is in the future: " + createdVersionMajor);
        }

        if (createdVersionMajor < 6)
        {
            throw new ArgumentException("createdVersionMajor must be >= 6, got: " + createdVersionMajor);
        }

        if (createdVersionMajor >= 7 && minVersion == null)
        {
            throw new ArgumentException("minVersion must be set when createdVersionMajor is >= 7");
        }
    }
}