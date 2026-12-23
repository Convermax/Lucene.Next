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
public abstract class StringHelper
{
    /// <summary>
    /// Compares two {@link BytesRef}, element by element, and returns the number of elements common to
    /// both arrays (from the start of each). This method assumes currentTerm comes after priorTerm.
    /// </summary>
    /// <param name = "priorTerm">The first {@link BytesRef} to compare</param>
    /// <param name = "currentTerm">The second {@link BytesRef} to compare</param>
    /// <returns>The number of common elements (from the start of each).</returns>
    public static int BytesDifference(BytesRef priorTerm, BytesRef currentTerm)
    {
        int mismatch = DummyArrays.Mismatch(priorTerm.bytes, priorTerm.offset, priorTerm.offset + priorTerm.length, currentTerm.bytes, currentTerm.offset, currentTerm.offset + currentTerm.length);
        if (mismatch < 0)
        {
            throw new ArgumentException("terms out of order: priorTerm=" + priorTerm + ",currentTerm=" + currentTerm);
        }

        return mismatch;
    }

    /// <summary>
    /// Returns the length of {@code currentTerm} needed for use as a sort key. so that {@link
    /// BytesRef#compareTo(BytesRef)} still returns the same result. This method assumes currentTerm
    /// comes after priorTerm.
    /// </summary>
    public static int SortKeyLength(BytesRef priorTerm, BytesRef currentTerm)
    {
        return BytesDifference(priorTerm, currentTerm) + 1;
    }

    /// <summary>
    /// Returns <code>true</code> iff the ref starts with the given prefix. Otherwise <code>false
    /// </code>.
    /// </summary>
    /// <param name = "ref">the {@code byte[]} to test</param>
    /// <param name = "prefix">the expected prefix</param>
    /// <returns>Returns <code>true</code> iff the ref starts with the given prefix. Otherwise <code>
    ///     false</code>.</returns>
    public static bool StartsWith(byte[] @ref, BytesRef prefix)
    {
        // not long enough to start with the prefix
        if (@ref.Length < prefix.length)
        {
            return false;
        }

        return DummyArrays.Equals(@ref, 0, prefix.length, prefix.bytes, prefix.offset, prefix.offset + prefix.length);
    }

    /// <summary>
    /// Returns <code>true</code> iff the ref starts with the given prefix. Otherwise <code>false
    /// </code>.
    /// </summary>
    /// <param name = "ref">the {@link BytesRef} to test</param>
    /// <param name = "prefix">the expected prefix</param>
    /// <returns>Returns <code>true</code> iff the ref starts with the given prefix. Otherwise <code>
    ///     false</code>.</returns>
    public static bool StartsWith(BytesRef @ref, BytesRef prefix)
    {
        // not long enough to start with the prefix
        if (@ref.length < prefix.length)
        {
            return false;
        }

        return DummyArrays.Equals(@ref.bytes, @ref.offset, @ref.offset + prefix.length, prefix.bytes, prefix.offset, prefix.offset + prefix.length);
    }

    /// <summary>
    /// Returns <code>true</code> iff the ref ends with the given suffix. Otherwise <code>false</code>.
    /// </summary>
    /// <param name = "ref">the {@link BytesRef} to test</param>
    /// <param name = "suffix">the expected suffix</param>
    /// <returns>Returns <code>true</code> iff the ref ends with the given suffix. Otherwise <code>false
    ///     </code>.</returns>
    public static bool EndsWith(BytesRef @ref, BytesRef suffix)
    {
        int startAt = @ref.length - suffix.length;
        // not long enough to start with the suffix
        if (startAt < 0)
        {
            return false;
        }

        return DummyArrays.Equals(@ref.bytes, @ref.offset + startAt, @ref.offset + startAt + suffix.length, suffix.bytes, suffix.offset, suffix.offset + suffix.length);
    }

    /// <summary>
    /// Pass this as the seed to {@link #murmurhash3_x86_32}.
    /// </summary>
     // Poached from Guava: set a different salt/seed
    // for each JVM instance, to frustrate hash key collision
    // denial of service attacks, and to catch any places that
    // somehow rely on hash function/order across JVM
    // instances:
    public static int GOOD_FAST_HASH_SEED;
    static void StringHelperBaseInit()
    {
        string prop = DummySystem.GetProperty("tests.seed");
        if (prop != null)
        {
            // So if there is a test failure that relied on hash
            // order, we remain reproducible based on the test seed:
            GOOD_FAST_HASH_SEED = prop.GetHashCode();
        }
        else
        {
            GOOD_FAST_HASH_SEED = (int)(DummySystem.CurrentTimeMillis());
        }
    }

    /// <summary>
    /// Returns the MurmurHash3_x86_32 hash. Original source/tests at
    /// https://github.com/yonik/java_util/
    /// </summary>
    public static int Murmurhash3_x86_32(byte[] data, int offset, int len, int seed)
    {
        int c1 = unchecked((int)0xcc9e2d51);
        int c2 = 0x1b873593;
        int h1 = seed;
        // round down to 4 byte block
        int roundedEnd = unchecked((int)(offset + (len & 0xfffffffc)));
        for (int i = offset; i < roundedEnd; i += 4)
        {
            // little endian load order
            int ko = (int)(BitUtil.VH_LE_INT.Get(data, i));
            ko *= c1;
            ko = Integer.RotateLeft(ko, 15);
            ko *= c2;
            h1 ^= ko;
            h1 = Integer.RotateLeft(h1, 13);
            h1 = unchecked((int)(h1 * 5 + 0xe6546b64));
        }

        // tail
        int k1 = 0;
        switch (len & 0x03)
        {
            case 3:
                k1 = (data[roundedEnd + 2] & 0xff) << 16;
                goto case 2;
            case 2:
                k1 |= (data[roundedEnd + 1] & 0xff) << 8;
                goto case 1;
            case 1:
                k1 |= (data[roundedEnd] & 0xff);
                k1 *= c1;
                k1 = Integer.RotateLeft(k1, 15);
                k1 *= c2;
                h1 ^= k1;
                break;
        }

        // finalization
        h1 ^= len;
        // fmix(h1);
        h1 ^= h1 >>> 16;
        h1 *= unchecked((int)0x85ebca6b);
        h1 ^= h1 >>> 13;
        h1 *= unchecked((int)0xc2b2ae35);
        h1 ^= h1 >>> 16;
        return h1;
    }

    public static int Murmurhash3_x86_32(BytesRef bytes, int seed)
    {
        return Murmurhash3_x86_32(bytes.bytes, bytes.offset, bytes.length, seed);
    }

    /// <summary>
    /// Generates 128-bit hash from the byte array with the given offset, length and seed.
    /// 
    /// <p>The code is adopted from Apache Commons (<a 
    ///href="https://commons.apache.org/proper/commons-codec/jacoco/org.apache.commons.codec.digest/MurmurHash3.java.html">link</a>)
    /// </summary>
    /// <param name = "data">The input byte array</param>
    /// <param name = "offset">The first element of array</param>
    /// <param name = "length">The length of array</param>
    /// <param name = "seed">The initial seed value</param>
    /// <returns>The 128-bit hash (2 longs)</returns>
    public static long[] Murmurhash3_x64_128(byte[] data, int offset, int length, int seed)
    {
        // Use an unsigned 32-bit integer as the seed
        return Murmurhash3_x64_128(data, offset, length, seed & 0xFFFFFFFFL);
    }

    private static long[] Murmurhash3_x64_128(byte[] data, int offset, int length, long seed)
    {
        long h1 = seed;
        long h2 = seed;
        int nblocks = length >> 4;
        // Constants for 128-bit variant
        long C1 = unchecked((long)0x87c37b91114253d5L);
        long C2 = 0x4cf5ad432745937fL;
        int R1 = 31;
        int R2 = 27;
        int R3 = 33;
        int M = 5;
        int N1 = 0x52dce729;
        int N2 = 0x38495ab5;
        // body
        for (int i = 0; i < nblocks; i++)
        {
            int index = offset + (i << 4);
            long k1 = (long)(BitUtil.VH_LE_LONG.Get(data, index));
            long k2 = (long)(BitUtil.VH_LE_LONG.Get(data, index + 8));
            // mix functions for k1
            k1 *= C1;
            k1 = LongUtils.RotateLeft(k1, R1);
            k1 *= C2;
            h1 ^= k1;
            h1 = LongUtils.RotateLeft(h1, R2);
            h1 += h2;
            h1 = h1 * M + N1;
            // mix functions for k2
            k2 *= C2;
            k2 = LongUtils.RotateLeft(k2, R3);
            k2 *= C1;
            h2 ^= k2;
            h2 = LongUtils.RotateLeft(h2, R1);
            h2 += h1;
            h2 = h2 * M + N2;
        }
        { 
        // tail
        long k1 = 0;
        long k2 = 0;
        int index = offset + (nblocks << 4);
        switch (length & 0x0F)
        {
            case 15:
                k2 ^= ((long)(data[index + 14]) & 0xff) << 48;
                goto case 14;
            case 14:
                k2 ^= ((long)(data[index + 13]) & 0xff) << 40;
                goto case 13;
            case 13:
                k2 ^= ((long)(data[index + 12]) & 0xff) << 32;
                goto case 12;
            case 12:
                k2 ^= ((long)(data[index + 11]) & 0xff) << 24;
                goto case 11;
            case 11:
                k2 ^= ((long)(data[index + 10]) & 0xff) << 16;
                goto case 10;
            case 10:
                k2 ^= ((long)(data[index + 9]) & 0xff) << 8;
                goto case 9;
            case 9:
                k2 ^= data[index + 8] & 0xff;
                k2 *= C2;
                k2 = LongUtils.RotateLeft(k2, R3);
                k2 *= C1;
                h2 ^= k2;
                goto case 8;
            case 8:
                k1 ^= ((long)(data[index + 7]) & 0xff) << 56;
                goto case 7;
            case 7:
                k1 ^= ((long)(data[index + 6]) & 0xff) << 48;
                goto case 6;
            case 6:
                k1 ^= ((long)(data[index + 5]) & 0xff) << 40;
                goto case 5;
            case 5:
                k1 ^= ((long)(data[index + 4]) & 0xff) << 32;
                goto case 4;
            case 4:
                k1 ^= ((long)(data[index + 3]) & 0xff) << 24;
                goto case 3;
            case 3:
                k1 ^= ((long)(data[index + 2]) & 0xff) << 16;
                goto case 2;
            case 2:
                k1 ^= ((long)(data[index + 1]) & 0xff) << 8;
                goto case 1;
            case 1:
                k1 ^= data[index] & 0xff;
                k1 *= C1;
                k1 = LongUtils.RotateLeft(k1, R1);
                k1 *= C2;
                h1 ^= k1;
                break;
        }

        // finalization
        h1 ^= length;
        h2 ^= length;
        h1 += h2;
        h2 += h1;
        h1 = Fmix64(h1);
        h2 = Fmix64(h2);
        h1 += h2;
        h2 += h1;
        return new long[]
        {
            h1,
            h2
        };
        }
    }

    /// <summary>
    /// Performs the final avalanche mix step of the 64-bit hash function.
    /// </summary>
    /// <param name = "hash">The current hash</param>
    /// <returns>The final hash</returns>
    private static long Fmix64(long hash)
    {
        hash ^= (hash >>> 33);
        hash *= unchecked((long)0xff51afd7ed558ccdL);
        hash ^= (hash >>> 33);
        hash *= unchecked((long)0xc4ceb9fe1a85ec53L);
        hash ^= (hash >>> 33);
        return hash;
    }

    /// <summary>
    /// Generates 128-bit hash from the byte array with the given offset, length and seed.
    /// 
    /// <p>The code is adopted from Apache Commons (<a 
    ///href="https://commons.apache.org/proper/commons-codec/jacoco/org.apache.commons.codec.digest/MurmurHash3.java.html">link</a>)
    /// </summary>
    /// <param name = "data">The input data</param>
    /// <returns>The 128-bit hash (2 longs)</returns>
    public static long[] Murmurhash3_x64_128(BytesRef data)
    {
        return Murmurhash3_x64_128(data.bytes, data.offset, data.length, 104729);
    }

    // Holds 128 bit unsigned value:
    private static readonly AtomicReference<SpecialNullable<BigInteger>> nextId;
    private static readonly BigInteger mask128;
    static StringHelper()
    {
        StringHelperBaseInit();
        // 128 bit unsigned mask
        byte[] maskBytes128 = new byte[16];
        DummyArrays.Fill(maskBytes128, (byte)(0xff));
        mask128 = NumberUtils.CreateBigInteger(1, maskBytes128);
        string prop = DummySystem.GetProperty("tests.seed");
        // State for xorshift128:
        long x0;
        long x1;
        if (prop != null)
        {
            // So if there is a test failure that somehow relied on this id,
            // we remain reproducible based on the test seed:
            if (prop.Length > 8)
            {
                prop = prop.Substring(prop.Length - 8);
            }

            x0 = Convert.ToInt64(prop, 16);
            x1 = x0;
        }
        else
        {
            // seed from /dev/urandom, if its available
            try
            {
                using (DataInputStream @is = new DataInputStream(Files.NewInputStream(new DirectoryInfo("/dev/urandom"))))
                {
                    x0 = @is.ReadLong();
                    x1 = @is.ReadLong();
                }
            }
            catch (Exception _)
            {
                // may not be available on this platform
                // fall back to lower quality randomness from 3 different sources:
                x0 = DummySystem.NanoTime();
                x1 = (long)(typeof(StringHelper).GetHashCode()) << 32;
                StringBuilder sb = new StringBuilder();
                // Properties can vary across JVM instances:
                try
                {
                    Properties p = DummySystem.GetProperties();
                    foreach (string s in p.StringPropertyNames())
                    {
                        sb.Append(s);
                        sb.Append(p.GetProperty(s));
                    }

                    x1 |= (long)sb.ToString().GetHashCode();
                }
                catch (SecurityException)
                {
                    // getting Properties requires wildcard read-write: may not be allowed
                    x1 |= (long)typeof(StringBuffer).GetHashCode();
                }
            }
        }

        // Use a few iterations of xorshift128 to scatter the seed
        // in case multiple Lucene instances starting up "near" the same
        // nanoTime, since we use ++ (mod 2^128) for full period cycle:
        for (int i = 0; i < 10; i++)
        {
            long s1 = x0;
            long s0 = x1;
            x0 = s0;
            // a
            s1 ^= s1 << 23;
            // b, c
            x1 = s1 ^ s0 ^ (s1 >>> 17) ^ (s0 >>> 26);
        }

        // 64-bit unsigned mask
        byte[] maskBytes64 = new byte[8];
        DummyArrays.Fill(maskBytes64, (byte)(0xff));
        BigInteger mask64 = NumberUtils.CreateBigInteger(1, maskBytes64);
        // First make unsigned versions of x0, x1:
        BigInteger unsignedX0 = new BigInteger(x0) & mask64;
        BigInteger unsignedX1 = new BigInteger(x1) & mask64;
        // Concatenate bits of x0 and x1, as unsigned 128 bit integer:
        nextId = new AtomicReference<SpecialNullable<BigInteger>>(new SpecialNullable<BigInteger>((unsignedX0 << (64)) | (unsignedX1)));
    }

    /// <summary>
    /// length in bytes of an ID
    /// </summary>
    public static readonly int ID_LENGTH = 16;
    /// <summary>
    /// Generates a non-cryptographic globally unique id.
    /// </summary>
    public static byte[] RandomId()
    {
        BigInteger next = nextId.GetAndUpdate(((n) => new SpecialNullable<BigInteger> ((n.Value +BigInteger.One) & (mask128))));
        byte[] bits = next.ToByteArray(isBigEndian: true);
        // toByteArray() always returns a sign bit, so it may require an extra byte (always zero)
        if (bits.Length > ID_LENGTH)
        {
            if (Asserts.Enabled && !(bits.Length == ID_LENGTH + 1))
                throw new InvalidOperationException("bits.length==ID_LENGTH+1");
            if (Asserts.Enabled && !(bits[0] == 0))
                throw new InvalidOperationException("bits[0]==0");
            return ArrayUtil.CopyOfSubArray(bits, 1, bits.Length);
        }
        else
        {
            byte[] result = new byte[ID_LENGTH];
            Array.Copy(bits, 0, result, result.Length - bits.Length, bits.Length);
            return result;
        }
    }

    /// <summary>
    /// Helper method to render an ID as a string, for debugging
    /// 
    /// <p>Returns the string {@code (null)} if the id is null. Otherwise, returns a string
    /// representation for debugging. Never throws an exception. The returned string may indicate if
    /// the id is definitely invalid.
    /// </summary>
    public static string IdToString(byte[] id)
    {
        if (id == null)
        {
            return "(null)";
        }
        else
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(DummyArrays.FormatHex(id));
            if (id.Length != ID_LENGTH)
            {
                sb.Append(" (INVALID FORMAT)");
            }

            return sb.ToString();
        }
    }

    /// <summary>
    /// Just converts each int in the incoming {@link IntsRef} to each byte in the returned {@link
    /// BytesRef}, throwing {@code IllegalArgumentException} if any int value is out of bounds for a
    /// byte.
    /// </summary>
    public static BytesRef IntsRefToBytesRef(IntsRef ints)
    {
        byte[] bytes = new byte[ints.length];
        for (int i = 0; i < ints.length; i++)
        {
            int x = ints.ints[ints.offset + i];
            if (x < 0 || x > 255)
            {
                throw new ArgumentException("int at pos=" + i + " with value=" + x + " is out-of-bounds for byte");
            }

            bytes[i] = (byte)(x);
        }

        return new BytesRef(bytes);
    }
}