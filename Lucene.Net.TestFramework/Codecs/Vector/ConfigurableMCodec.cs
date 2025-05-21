using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene99;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Tests.Codecs.Vector;
public class ConfigurableMCodec : FilterCodec
{
    private readonly KnnVectorsFormat knnVectorsFormat;
    public ConfigurableMCodec() : base("ConfigurableMCodec", TestUtil.GetDefaultCodec())
    {
        knnVectorsFormat = new Lucene99HnswVectorsFormat(128, 100);
    }

    public ConfigurableMCodec(int maxConn) : base("ConfigurableMCodec", TestUtil.GetDefaultCodec())
    {
        knnVectorsFormat = new Lucene99HnswVectorsFormat(maxConn, 100);
    }

    public override KnnVectorsFormat KnnVectorsFormat()
    {
        return knnVectorsFormat;
    }
}