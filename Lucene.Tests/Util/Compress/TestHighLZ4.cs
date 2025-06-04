using static Lucene.Util.Compress.LZ4;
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

namespace Lucene.Util.Compress;
public class TestHighLZ4 : LZ4TestCase
{
    protected override Lucene.Util.Compress.LZ4.HashTable NewHashTable()
    {
        LZ4.HashTable hashTable = new LZ4.HighCompressionHashTable();
        return new AssertingHashTable(hashTable);
    }
}