using Lucene.Codecs;
using Lucene.Store;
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
public sealed class ConnectionCostsWriter<T>
{
    private readonly Type implClazz;
    private readonly Special.ByteBuffer costs; // array is backward IDs first since get is called using the same backward ID
    // consecutively. maybe doesn't matter.
    private readonly int forwardSize;
    private readonly int backwardSize;
    /// <summary>
    /// Constructor for building. TODO: remove write access
    /// </summary>
    public ConnectionCostsWriter(Type implClazz, int forwardSize, int backwardSize)
    {
        this.implClazz = implClazz;
        this.forwardSize = forwardSize;
        this.backwardSize = backwardSize;
        this.costs = Special.ByteBuffer.Wrap(new byte[2 * backwardSize * forwardSize]);
    }

    public void Add(int forwardId, int backwardId, int cost)
    {
        int offset = (backwardId * forwardSize + forwardId) * 2;
        costs.PutShort(offset, (short)(cost));
    }

    private string GetBaseFileName()
    {
        return implClazz.GetName().Replace('.', '/');
    }

    public void Write(System.IO.DirectoryInfo baseDir, string connectionCostsCodecHeader, int dictCodecVersion)
    {
        Files.CreateDirectories(baseDir);
        string fileName = GetBaseFileName() + ConnectionCosts.FILENAME_SUFFIX;
        using (System.IO.Stream os = Files.NewOutputStream(baseDir.Resolve(fileName)))
        using (System.IO.Stream bos = new System.IO.BufferedStream(os))
        {
            Lucene.Store.DataOutput @out = new OutputStreamDataOutput(bos);
            CodecUtil.WriteHeader(@out, connectionCostsCodecHeader, dictCodecVersion);
            @out.WriteVInt(forwardSize);
            @out.WriteVInt(backwardSize);
            int last = 0;
            for (int i = 0; i < costs.Limit / 2; i++)
            {
                short cost = costs.GetShort(i * 2);
                int delta = (int)(cost) - last;
                @out.WriteZInt(delta);
                last = cost;
            }
        }
    }
}