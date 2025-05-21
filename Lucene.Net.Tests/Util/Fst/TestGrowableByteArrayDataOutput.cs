using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Util.Fst;
public class TestGrowableByteArrayDataOutput : LuceneTestCase
{
    public virtual void TestRandom()
    {
        int iters = AtLeast(10);
        int maxBytes = TEST_NIGHTLY ? 200000 : 20000;
        for (int iter = 0; iter < iters; iter++)
        {
            int numBytes = TestUtil.NextInt(Random(), 1, maxBytes);
            byte[] expected = new byte[numBytes];
            GrowableByteArrayDataOutput bytes = new GrowableByteArrayDataOutput();
            if (VERBOSE)
            {
                System.@out.Println("TEST: iter=" + iter + " numBytes=" + numBytes);
            }

            int pos = 0;
            while (pos < numBytes)
            {
                int op = Random().NextInt(2);
                if (VERBOSE)
                {
                    System.@out.Println("  cycle pos=" + pos);
                }

                switch (op)
                {
                    case 0:
                    {
                        // write random byte
                        byte b = (byte)(Random().NextInt(256));
                        if (VERBOSE)
                        {
                            System.@out.Println("    writeByte b=" + b);
                        }

                        expected[pos++] = b;
                        bytes.WriteByte(b);
                    }

                        break;
                    case 1:
                    {
                        // write random byte[]
                        int len = Random().NextInt(Math.Min(numBytes - pos, 100));
                        byte[] temp = new byte[len];
                        Random().NextBytes(temp);
                        if (VERBOSE)
                        {
                            System.@out.Println("    writeBytes len=" + len + " bytes=" + DummyArrays.ToString(temp));
                        }

                        Array.Copy(temp, 0, expected, pos, temp.Length);
                        bytes.WriteBytes(temp, 0, temp.Length);
                        pos += len;
                    }

                        break;
                }

                AssertEquals(pos, bytes.GetPosition());
                if (pos > 0 && Random().NextInt(50) == 17)
                {
                    // truncate
                    int len = TestUtil.NextInt(Random(), 1, Math.Min(pos, 100));
                    bytes.SetPosition(pos - len);
                    pos -= len;
                    DummyArrays.Fill(expected, pos, pos + len, (byte)(0));
                    if (VERBOSE)
                    {
                        System.@out.Println("    truncate len=" + len + " newPos=" + pos);
                    }
                }

                if ((pos > 0 && Random().NextInt(200) == 17))
                {
                    Verify(bytes, expected, pos);
                }
            }

            GrowableByteArrayDataOutput bytesToVerify;
            if (Random().NextBoolean())
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: save/load final bytes");
                }

                Org.Apache.Lucene.Store.Directory dir = NewDirectory();
                Org.Apache.Lucene.Store.IndexOutput @out = dir.CreateOutput("bytes", IOContext.DEFAULT);
                bytes.WriteTo(@out);
                @out.Dispose();
                IndexInput @in = dir.OpenInput("bytes", IOContext.DEFAULT);
                bytesToVerify = new GrowableByteArrayDataOutput();
                bytesToVerify.CopyBytes(@in, numBytes);
                @in.Dispose();
                dir.Dispose();
            }
            else
            {
                bytesToVerify = bytes;
            }

            Verify(bytesToVerify, expected, numBytes);
        }
    }

    public virtual void TestCopyBytesOnByteStore()
    {
        byte[] bytes = new byte[1024 * 8 + 10];
        byte[] bytesout = new byte[bytes.Length];
        Random().NextBytes(bytes);
        int offset = TestUtil.NextInt(Random(), 0, 100);
        int len = bytes.Length - offset;
        ByteArrayDataInput @in = new ByteArrayDataInput(bytes, offset, len);
        GrowableByteArrayDataOutput o = new GrowableByteArrayDataOutput();
        o.CopyBytes(@in, len);
        o.WriteTo(0, bytesout, 0, len);
        AssertArrayEquals(ArrayUtil.CopyOfSubArray(bytesout, 0, len), ArrayUtil.CopyOfSubArray(bytes, offset, offset + len));
    }

    private void Verify(GrowableByteArrayDataOutput bytes, byte[] expected, int totalLength)
    {
        AssertEquals(totalLength, bytes.GetPosition());
        if (totalLength == 0)
        {
            return;
        }

        if (VERBOSE)
        {
            System.@out.Println("  verify...");
        }

        // First verify whole thing in one blast:
        System.IO.MemoryStream baos = new System.IO.MemoryStream();
        bytes.WriteTo(new OutputStreamDataOutput(baos));
        byte[] actual = baos.ToByteArray();
        AssertEquals(totalLength, actual.Length);
        for (int i = 0; i < totalLength; i++)
        {
            AssertEquals("byte @ index=" + i, expected[i], actual[i]);
        }
    }
}