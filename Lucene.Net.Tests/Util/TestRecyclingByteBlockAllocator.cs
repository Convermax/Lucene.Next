using Lucene.Tests.Util;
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

namespace Lucene.Util;
public class TestRecyclingByteBlockAllocator : LuceneTestCase
{
    /// <summary>
    /// </summary>
    [Before]
    public override void SetUp()
    {
        base.SetUp();
    }

    private RecyclingByteBlockAllocator NewAllocator()
    {
        return new RecyclingByteBlockAllocator(Random().NextInt(97), Counter.NewCounter());
    }

    [Test]
    public virtual void TestAllocate()
    {
        RecyclingByteBlockAllocator allocator = NewAllocator();
        HashSet<byte[]> set = new HashSet();
        byte[] block = allocator.GetByteBlock();
        set.Add(block);
        AssertNotNull(block);
        int size = block.Length;
        int num = AtLeast(97);
        for (int i = 0; i < num; i++)
        {
            block = allocator.GetByteBlock();
            AssertNotNull(block);
            AssertEquals(size, block.Length);
            AssertTrue("block is returned twice", set.Add(block));
            // zero based + 1
            AssertEquals(size * (i + 2), allocator.BytesUsed());
            AssertEquals(0, allocator.NumBufferedBlocks());
        }
    }

    [Test]
    public virtual void TestAllocateAndRecycle()
    {
        RecyclingByteBlockAllocator allocator = NewAllocator();
        HashSet<byte[]> allocated = new HashSet();
        byte[] block = allocator.GetByteBlock();
        allocated.Add(block);
        AssertNotNull(block);
        int size = block.Length;
        int numIters = AtLeast(97);
        for (int i = 0; i < numIters; i++)
        {
            int num = 1 + Random().NextInt(39);
            for (int j = 0; j < num; j++)
            {
                block = allocator.GetByteBlock();
                AssertNotNull(block);
                AssertEquals(size, block.Length);
                AssertTrue("block is returned twice", allocated.Add(block));
                AssertEquals(size * (allocated.Count + allocator.NumBufferedBlocks()), allocator.BytesUsed());
            }

            byte[][] array = allocated.ToArray(new byte[0][]);
            int begin = Random().NextInt(array.Length);
            int end = begin + Random().NextInt(array.Length - begin);
            IList<byte[]> selected = new List();
            for (int j = begin; j < end; j++)
            {
                selected.Add(array[j]);
            }

            allocator.RecycleByteBlocks(array, begin, end);
            for (int j = begin; j < end; j++)
            {
                AssertNull(array[j]);
                byte[] b = selected.Remove(0);
                AssertTrue(allocated.Remove(b));
            }
        }
    }

    [Test]
    public virtual void TestAllocateAndFree()
    {
        RecyclingByteBlockAllocator allocator = NewAllocator();
        HashSet<byte[]> allocated = new HashSet();
        int freeButAllocated = 0;
        byte[] block = allocator.GetByteBlock();
        allocated.Add(block);
        AssertNotNull(block);
        int size = block.Length;
        int numIters = AtLeast(97);
        for (int i = 0; i < numIters; i++)
        {
            int num = 1 + Random().NextInt(39);
            for (int j = 0; j < num; j++)
            {
                block = allocator.GetByteBlock();
                freeButAllocated = Math.Max(0, freeButAllocated - 1);
                AssertNotNull(block);
                AssertEquals(size, block.Length);
                AssertTrue("block is returned twice", allocated.Add(block));
                AssertEquals(size * (allocated.Count + allocator.NumBufferedBlocks()), allocator.BytesUsed());
            }

            byte[][] array = allocated.ToArray(new byte[0][]);
            int begin = Random().NextInt(array.Length);
            int end = begin + Random().NextInt(array.Length - begin);
            for (int j = begin; j < end; j++)
            {
                byte[] b = array[j];
                AssertTrue(allocated.Remove(b));
            }

            allocator.RecycleByteBlocks(array, begin, end);
            for (int j = begin; j < end; j++)
            {
                AssertNull(array[j]);
            }

            // randomly free blocks
            int numFreeBlocks = allocator.NumBufferedBlocks();
            int freeBlocks = allocator.FreeBlocks(Random().NextInt(7 + allocator.MaxBufferedBlocks()));
            AssertEquals(allocator.NumBufferedBlocks(), numFreeBlocks - freeBlocks);
        }
    }
}