using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Util.Fst;
public class TestUtil : LuceneTestCase
{
    public virtual void TestBinarySearch()
    {
        // Create a node with 8 arcs spanning (z-A) and ensure it is encoded as a packed array
        // requiring binary search.
        IList<string> letters = DummyArrays.AsList("A", "E", "J", "K", "L", "O", "T", "z");
        FST<object> fst = BuildFST(letters, true, false);
        FST<object>.Arc<object> arc = fst.GetFirstArc(new FST<object>.Arc<object>());
        arc = fst.ReadFirstTargetArc(arc, arc, fst.GetBytesReader());
        for (int i = 0; i < letters.Count; i++)
        {
            AssertEquals(i, Util.BinarySearch(fst, arc, letters[i].CharAt(0)));
        }

        // before the first
        AssertEquals(-1, Util.BinarySearch(fst, arc, ' '));
        // after the last
        AssertEquals(-1 - letters.Count, Util.BinarySearch(fst, arc, '~'));
        AssertEquals(-2, Util.BinarySearch(fst, arc, 'B'));
        AssertEquals(-2, Util.BinarySearch(fst, arc, 'C'));
        AssertEquals(-7, Util.BinarySearch(fst, arc, 'P'));
    }

    public virtual void TestContinuous()
    {
        IList<string> letters = DummyArrays.AsList("A", "B", "C", "D", "E", "F", "G", "H");
        FST<object> fst = BuildFST(letters, true, false);
        FST<object>.Arc<object> first = fst.GetFirstArc(new FST<object>.Arc<object>());
        FST<object>.Arc<object> arc = new FST<object>.Arc<object>();
        FST.BytesReader @in = fst.GetBytesReader();
        foreach (string letter in letters)
        {
            char c = letter.CharAt(0);
            arc = Util.ReadCeilArc(c, fst, first, arc, @in);
            AssertNotNull(arc);
            AssertEquals(c, arc.Label());
        }

        // in the middle
        AssertEquals('F', Util.ReadCeilArc('F', fst, first, arc, @in).Label());
        // no following arcs
        AssertNull(Util.ReadCeilArc('A', fst, arc, arc, @in));
    }

    public virtual void TestReadCeilArcPackedArray()
    {
        IList<string> letters = DummyArrays.AsList("A", "E", "J", "K", "L", "O", "T", "z");
        VerifyReadCeilArc(letters, true, false);
    }

    public virtual void TestReadCeilArcArrayWithGaps()
    {
        IList<string> letters = DummyArrays.AsList("A", "E", "J", "K", "L", "O", "T");
        VerifyReadCeilArc(letters, true, true);
    }

    public virtual void TestReadCeilArcList()
    {
        IList<string> letters = DummyArrays.AsList("A", "E", "J", "K", "L", "O", "T", "z");
        VerifyReadCeilArc(letters, false, false);
    }

    private void VerifyReadCeilArc(IList<string> letters, bool allowArrayArcs, bool allowDirectAddressing)
    {
        FST<object> fst = BuildFST(letters, allowArrayArcs, allowDirectAddressing);
        FST<object>.Arc<object> first = fst.GetFirstArc(new FST<object>.Arc<object>());
        FST<object>.Arc<object> arc = new FST<object>.Arc<object>();
        FST.BytesReader @in = fst.GetBytesReader();
        foreach (string letter in letters)
        {
            char c = letter.CharAt(0);
            arc = Util.ReadCeilArc(c, fst, first, arc, @in);
            AssertNotNull(arc);
            AssertEquals(c, arc.Label());
        }

        // before the first
        AssertEquals('A', Util.ReadCeilArc(' ', fst, first, arc, @in).Label());
        // after the last
        AssertNull(Util.ReadCeilArc('~', fst, first, arc, @in));
        // in the middle
        AssertEquals('J', Util.ReadCeilArc('F', fst, first, arc, @in).Label());
        // no following arcs
        AssertNull(Util.ReadCeilArc('Z', fst, arc, arc, @in));
    }

    private FST<object> BuildFST(IList<string> words, bool allowArrayArcs, bool allowDirectAddressing)
    {
        Outputs<object> outputs = NoOutputs.GetSingleton();
        FSTCompiler<object>.Builder<object> builder = new FSTCompiler<object>.Builder<object>(FST<object>.INPUT_TYPE.BYTE1, outputs).AllowFixedLengthArcs(allowArrayArcs);
        if (!allowDirectAddressing)
        {
            builder.DirectAddressingMaxOversizingFactor(-1F);
        }

        FSTCompiler<object> fstCompiler = builder.Build();
        foreach (string word in words)
        {
            fstCompiler.Add(Util.ToIntsRef(new BytesRef(word), new IntsRefBuilder()), outputs.GetNoOutput());
        }

        return FST<object>.FromFSTReader(fstCompiler.Compile(), fstCompiler.GetFSTReader());
    }
}