using static System.MatcherAssert;
using static System.MatcherAssert.Matchers;
using static Lucene.Codecs.Lucene99.Lucene99HnswVectorsFormat;
using Lucene.Codecs;
using Lucene.Codecs.Blocktreeords;
using Lucene.Codecs.Lucene104;
using Lucene.Codecs.Lucene90;
using Lucene.Codecs.Lucene99;
using Lucene.Codecs.Perfield;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Codecs.Asserting;
using Lucene.Tests.Codecs.Blockterms;
using Lucene.Tests.Mockfile;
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

namespace Lucene.Tests.Util;
public sealed class TestUtil
{
    private TestUtil()
    {
    }

    /// <summary>
    /// A comparator that compares UTF-16 strings / char sequences according to Unicode code point
    /// order. This can be used to verify {@link BytesRef} order.
    /// 
    /// <p><b>Warning:</b> This comparator is rather inefficient, because it converts the strings to a
    /// {@code int[]} array on each invocation.
    /// </summary>
    public static readonly IComparer<string> STRING_CODEPOINT_COMPARATOR = WrapperUtils.Create<string>((a, b) =>
    {
        int[] aCodePoints = a.CodePoints().ToArray();
        int[] bCodePoints = b.CodePoints().ToArray();
        for (int i = 0, c = Math.Min(aCodePoints.Length, bCodePoints.Length); i < c; i++)
        {
            if (aCodePoints[i] < bCodePoints[i])
            {
                return -1;
            }
            else if (aCodePoints[i] > bCodePoints[i])
            {
                return 1;
            }
        }

        return aCodePoints.Length - bCodePoints.Length;
    });
    /// <summary>
    /// Convenience method unzipping zipName into destDir. You must pass it a clean destDir.
    /// 
    /// <p>Closes the given InputStream after extracting!
    /// </summary>
    public static void Unzip(System.IO.Stream @in, System.IO.FileSystemInfo destDir)
    {
        @in = new System.IO.BufferedStream(@in);
        using (ZipInputStream zipInput = new ZipInputStream(@in))
        {
            ZipEntry entry;
            byte[] buffer = new byte[8192];
            while ((entry = zipInput.GetNextEntry()) != null)
            {
                System.IO.FileSystemInfo targetFile = destDir.Resolve(entry.GetName());
                // be on the safe side: do not rely on that directories are always extracted
                // before their children (although this makes sense, but is it guaranteed?)
                Files.CreateDirectories(targetFile.GetParent());
                if (!entry.IsDirectory())
                {
                    System.IO.Stream @out = Files.NewOutputStream(targetFile);
                    int len;
                    while ((len = zipInput.Read(buffer)) >= 0)
                    {
                        @out.Write(buffer, 0, len);
                    }

                    @out.Dispose();
                }

                zipInput.CloseEntry();
            }
        }
    }

    /// <summary>
    /// Checks that the provided iterator is well-formed.
    /// 
    /// <ul>
    ///   <li>is read-only: does not allow {@code remove}
    ///   <li>returns {@code expectedSize} number of elements
    ///   <li>does not return null elements, unless {@code allowNull} is true.
    ///   <li>throws NoSuchElementException if {@code next} is called after {@code hasNext} returns
    ///       false.
    /// </ul>
    /// </summary>
    public static void CheckIterator<T>(IEnumerator<T> iterator, long expectedSize, bool allowNull)
    {
        for (long i = 0; i < expectedSize; i++)
        {
            bool hasNext = iterator.MoveNext();
            if (!(hasNext))
                throw new InvalidOperationException("hasNext");
            T v = iterator.Current;
            if (!(allowNull || v != null))
                throw new InvalidOperationException("allowNull||v!=null");
            // for the first element, check that remove is not supported
            if (i == 0)
            {
                throw new NotImplementedException("Do something with remove check");
                try
                {
                    //iterator.Remove();
                    throw new InvalidOperationException("broken iterator (supports remove): " + iterator);
                }
                catch (NotSupportedException _)
                {
                }
            }
        }

        throw new NotImplementedException("Do something with has next check");
        //if (!(!iterator.HasNext()))
        //    throw new InvalidOperationException("!iterator.HasNext()");
        try
        {
            iterator.Next();
            throw new InvalidOperationException("broken iterator (allows next() when hasNext==false) " + iterator);
        }
        catch (NoSuchElementException _)
        {
        }
    }

    /// <summary>
    /// Checks that the provided iterator is well-formed.
    /// 
    /// <ul>
    ///   <li>is read-only: does not allow {@code remove}
    ///   <li>does not return null elements.
    ///   <li>throws NoSuchElementException if {@code next} is called after {@code hasNext} returns
    ///       false.
    /// </ul>
    /// </summary>
    public static void CheckIterator<T>(IEnumerator<T> iterator)
    {
        while (iterator.MoveNext())
        {
            T v = iterator.Current;
            if (!(v != null))
                throw new InvalidOperationException("v!=null");
            try
            {
                throw new NotImplementedException("Do something with remove check");
                //iterator.Remove();
                throw new InvalidOperationException("broken iterator (supports remove): " + iterator);
            }
            catch (NotSupportedException _)
            {
            }
        }

        try
        {
            iterator.Next();
            throw new InvalidOperationException("broken iterator (allows next() when hasNext==false) " + iterator);
        }
        catch (NoSuchElementException _)
        {
        }
    }

    /// <summary>
    /// Checks that the provided collection is read-only.
    /// </summary>
    /// <remarks>@see#checkIterator(Iterator)</remarks>
    public static void CheckReadOnly<T>(ICollection<T> coll)
    {
        int size = 0;
        foreach (T _ in coll)
        {
            size += 1;
        }

        if (size != coll.Count)
        {
            throw new InvalidOperationException("broken collection, reported size is " + coll.Count + " but iterator has " + size + " elements: " + coll);
        }

        if (coll.IsEmpty() == false)
        {
            try
            {
                coll.Remove(coll.GetEnumerator().Next());
                throw new InvalidOperationException("broken collection (supports remove): " + coll);
            }
            catch (NotSupportedException _)
            {
            }
        }

        try
        {
            coll.Add(default(T));
            throw new InvalidOperationException("broken collection (supports add): " + coll);
        }
        catch (NotSupportedException _)
        {
        }

        try
        {
            coll.AddAll(Collections.Singleton(default(T)));
            throw new InvalidOperationException("broken collection (supports addAll): " + coll);
        }
        catch (NotSupportedException _)
        {
        }

        CheckIterator(coll.GetEnumerator());
    }

    public static void SyncConcurrentMerges(Lucene.Index.IndexWriter writer)
    {
        SyncConcurrentMerges(writer.GetConfig().GetMergeScheduler());
    }

    public static void SyncConcurrentMerges(MergeScheduler ms)
    {
        if (ms is ConcurrentMergeScheduler)
            ((ConcurrentMergeScheduler)(ms)).Sync();
    }

    /// <summary>
    /// This runs the CheckIndex tool on the index in. If any issues are hit, a RuntimeException is
    /// thrown; else, true is returned.
    /// </summary>
    public static CheckIndex.Status CheckIndex(Lucene.Store.Directory dir)
    {
        return CheckIndex(dir, Lucene.Index.CheckIndex.Level.MIN_LEVEL_FOR_SLOW_CHECKS);
    }

    public static CheckIndex.Status CheckIndex(Lucene.Store.Directory dir, int level)
    {
        return CheckIndex(dir, level, false, true, null);
    }

    /// <summary>
    /// If failFast is true, then throw the first exception when index corruption is hit, instead of
    /// moving on to other fields/segments to look for any other corruption.
    /// </summary>
    public static CheckIndex.Status CheckIndex(Lucene.Store.Directory dir, int level, bool failFast, bool concurrent, System.IO.MemoryStream output)
    {
        if (output == null)
        {
            output = new System.IO.MemoryStream(1024);
        }

        // TODO: actually use the dir's locking, unless test uses a special method?
        // some tests e.g. exception tests become much more complicated if they have to close the writer
        using (CheckIndex checker = new CheckIndex(dir, NoLockFactory.INSTANCE.ObtainLock(dir, "bogus")))
        {
            checker.SetLevel(level);
            checker.SetFailFast(failFast);
            checker.SetInfoStream(new System.IO.StreamWriter(output, Encoding.UTF8).WithFlush(), false);
            if (concurrent)
            {
                checker.SetThreadCount(RandomNumbers.RandomIntBetween(LuceneTestCase.Random(), 2, 5));
            }
            else
            {
                checker.SetThreadCount(1);
            }

            CheckIndex.Status indexStatus = checker.DoCheckIndex(null);
            if (indexStatus == null || indexStatus.clean == false)
            {
                DummySystem.@out.Println("CheckIndex failed");
                DummySystem.@out.Println(output.ToString(Encoding.UTF8));
                throw new Exception("CheckIndex failed");
            }
            else
            {
                if (LuceneTestCase.INFOSTREAM)
                {
                    DummySystem.@out.Println(output.ToString(Encoding.UTF8));
                }

                return indexStatus;
            }
        }
    }

    /// <summary>
    /// This runs the CheckIndex tool on the Reader. If any issues are hit, a RuntimeException is
    /// thrown
    /// </summary>
    public static void CheckReader(IndexReader reader)
    {
        foreach (LeafReaderContext context in reader.Leaves())
        {
            CheckReader(context.Reader(), Lucene.Index.CheckIndex.Level.MIN_LEVEL_FOR_SLOW_CHECKS);
        }
    }

    public static void CheckReader(LeafReader reader, int level)
    {
        System.IO.MemoryStream bos = new System.IO.MemoryStream(1024);
        System.IO.StreamWriter infoStream = new System.IO.StreamWriter(bos, Encoding.UTF8);
        CodecReader codecReader;
        if (reader is CodecReader)
        {
            codecReader = (CodecReader)(reader);
            reader.CheckIntegrity();
        }
        else
        {
            codecReader = SlowCodecReaderWrapper.Wrap(reader);
        }

        Lucene.Index.CheckIndex.TestLiveDocs(codecReader, infoStream, true);
        Lucene.Index.CheckIndex.TestFieldInfos(codecReader, infoStream, true);
        Lucene.Index.CheckIndex.TestFieldNorms(codecReader, infoStream, true);
        Lucene.Index.CheckIndex.TestPostings(codecReader, infoStream, false, level, true);
        Lucene.Index.CheckIndex.TestStoredFields(codecReader, infoStream, true);
        Lucene.Index.CheckIndex.TestTermVectors(codecReader, infoStream, false, level, true);
        Lucene.Index.CheckIndex.TestDocValues(codecReader, infoStream, true);
        Lucene.Index.CheckIndex.TestPoints(codecReader, infoStream, true);
        // some checks really against the reader API
        CheckReaderSanity(reader);
        if (LuceneTestCase.INFOSTREAM)
        {
            DummySystem.@out.Println(bos.ToString(Encoding.UTF8));
        }

        // FieldInfos should be cached at the reader and always return the same instance
        if (reader.GetFieldInfos() != reader.GetFieldInfos())
        {
            throw new Exception("getFieldInfos() returned different instances for class: " + reader.GetType());
        }
    }

    // used by TestUtil.checkReader to check some things really unrelated to the index,
    // just looking for bugs in indexreader implementations.
    private static void CheckReaderSanity(LeafReader reader)
    {
        foreach (FieldInfo info in reader.GetFieldInfos())
        {
            // reader shouldn't return normValues if the field does not have them
            if (!info.HasNorms())
            {
                if (reader.GetNormValues(info.name) != null)
                {
                    throw new Exception("field: " + info.name + " should omit norms but has them!");
                }
            }

            // reader shouldn't return docValues if the field does not have them
            // reader shouldn't return multiple docvalues types for the same field.
            switch (info.GetDocValuesType())
            {
                case DocValuesType.NONE:
                    if (reader.GetBinaryDocValues(info.name) != null || reader.GetNumericDocValues(info.name) != null || reader.GetSortedDocValues(info.name) != null || reader.GetSortedSetDocValues(info.name) != null)
                    {
                        throw new Exception("field: " + info.name + " has docvalues but should omit them!");
                    }

                    break;
                case DocValuesType.SORTED:
                    if (reader.GetBinaryDocValues(info.name) != null || reader.GetNumericDocValues(info.name) != null || reader.GetSortedNumericDocValues(info.name) != null || reader.GetSortedSetDocValues(info.name) != null)
                    {
                        throw new Exception(info.name + " returns multiple docvalues types!");
                    }

                    break;
                case DocValuesType.SORTED_NUMERIC:
                    if (reader.GetBinaryDocValues(info.name) != null || reader.GetNumericDocValues(info.name) != null || reader.GetSortedSetDocValues(info.name) != null || reader.GetSortedDocValues(info.name) != null)
                    {
                        throw new Exception(info.name + " returns multiple docvalues types!");
                    }

                    break;
                case DocValuesType.SORTED_SET:
                    if (reader.GetBinaryDocValues(info.name) != null || reader.GetNumericDocValues(info.name) != null || reader.GetSortedNumericDocValues(info.name) != null || reader.GetSortedDocValues(info.name) != null)
                    {
                        throw new Exception(info.name + " returns multiple docvalues types!");
                    }

                    break;
                case DocValuesType.BINARY:
                    if (reader.GetNumericDocValues(info.name) != null || reader.GetSortedDocValues(info.name) != null || reader.GetSortedNumericDocValues(info.name) != null || reader.GetSortedSetDocValues(info.name) != null)
                    {
                        throw new Exception(info.name + " returns multiple docvalues types!");
                    }

                    break;
                case DocValuesType.NUMERIC:
                    if (reader.GetBinaryDocValues(info.name) != null || reader.GetSortedDocValues(info.name) != null || reader.GetSortedNumericDocValues(info.name) != null || reader.GetSortedSetDocValues(info.name) != null)
                    {
                        throw new Exception(info.name + " returns multiple docvalues types!");
                    }

                    break;
                default:
                    throw new InvalidOperationException();
                    break;
            }
        }
    }

    /// <summary>
    /// Returns true if the arguments are equal or within the range of allowed error (inclusive).
    /// Returns {@code false} if either of the arguments is NaN.
    /// 
    /// <p>Two float numbers are considered equal if there are {@code (maxUlps - 1)} (or fewer)
    /// floating point numbers between them, i.e. two adjacent floating point numbers are considered
    /// equal.
    /// 
    /// <p>Adapted from commons.numbers.core.Precision
    /// 
    /// <p>github: https://github.com/apache/commons-numbers release 1.2
    /// </summary>
    /// <param name = "x">first value</param>
    /// <param name = "y">second value</param>
    /// <param name = "maxUlps">{@code (maxUlps - 1)} is the number of floating point values between {@code x}
    ///     and {@code y}.</param>
    /// <returns>{@code true} if there are fewer than {@code maxUlps} floating point values between
    ///     {@code x} and {@code y}.</returns>
    public static bool FloatUlpEquals(float x, float y, short maxUlps)
    {
        int xInt = FloatUtils.FloatToRawIntBits(x);
        int yInt = FloatUtils.FloatToRawIntBits(y);
        if ((xInt ^ yInt) < 0)
        {
            // Numbers have opposite signs, take care of overflow.
            // Remove the sign bit to obtain the absolute ULP above zero.
            int deltaPlus = xInt & int.MaxValue;
            int deltaMinus = yInt & int.MaxValue;
            // Note:
            // If either value is NaN, the exponent bits are set to (255 << 23) and the
            // distance above 0.0 is always above a short ULP error. So omit the test
            // for NaN and return directly.
            // Avoid possible overflow from adding the deltas by splitting the comparison
            return deltaPlus <= maxUlps && deltaMinus <= (maxUlps - deltaPlus);
        }

        // Numbers have same sign, there is no risk of overflow.
        return Math.Abs(xInt - yInt) <= maxUlps && !float.IsNaN(x) && !float.IsNaN(y);
    }

    /// <summary>
    /// Returns true if the arguments are equal or within the range of allowed error (inclusive).
    /// Returns {@code false} if either of the arguments is NaN.
    /// 
    /// <p>Two double numbers are considered equal if there are {@code (maxUlps - 1)} (or fewer)
    /// floating point numbers between them, i.e. two adjacent floating point numbers are considered
    /// equal.
    /// 
    /// <p>Adapted from commons.numbers.core.Precision
    /// 
    /// <p>github: https://github.com/apache/commons-numbers release 1.2
    /// </summary>
    /// <param name = "x">first value</param>
    /// <param name = "y">second value</param>
    /// <param name = "maxUlps">{@code (maxUlps - 1)} is the number of floating point values between {@code x}
    ///     and {@code y}.</param>
    /// <returns>{@code true} if there are fewer than {@code maxUlps} floating point values between
    ///     {@code x} and {@code y}.</returns>
    public static bool DoubleUlpEquals(double x, double y, int maxUlps)
    {
        long xInt = DoubleUtils.DoubleToRawInt64Bits(x);
        long yInt = DoubleUtils.DoubleToRawInt64Bits(y);
        if ((xInt ^ yInt) < 0)
        {
            // Numbers have opposite signs, take care of overflow.
            // Remove the sign bit to obtain the absolute ULP above zero.
            long deltaPlus = xInt & long.MaxValue;
            long deltaMinus = yInt & long.MaxValue;
            // Note:
            // If either value is NaN, the exponent bits are set to (2047L << 52) and the
            // distance above 0.0 is always above an integer ULP error. So omit the test
            // for NaN and return directly.
            // Avoid possible overflow from adding the deltas by splitting the comparison
            return deltaPlus <= maxUlps && deltaMinus <= (maxUlps - deltaPlus);
        }

        // Numbers have same sign, there is no risk of overflow.
        return Math.Abs(xInt - yInt) <= maxUlps && !double.IsNaN(x) && !double.IsNaN(y);
    }

    /// <summary>
    /// start and end are BOTH inclusive
    /// </summary>
    public static int NextInt(Random r, int start, int end)
    {
        return RandomNumbers.RandomIntBetween(r, start, end);
    }

    /// <summary>
    /// start and end are BOTH inclusive
    /// </summary>
    public static long NextLong(Random r, long start, long end)
    {
        if (!(end >= start))
            throw new InvalidOperationException("start=" + start + ",end=" + end);
        BigInteger range = new BigInteger(end) +new BigInteger(1) - new BigInteger(start);
        if (range.CompareTo(new BigInteger(int.MaxValue)) <= 0)
        {
            return start + r.NextInt(range.IntValue());
        }
        else
        {
            // probably not evenly distributed when range is large, but OK for tests
            BigInteger augend = (new BigDecimal(range) * new BigDecimal(r.NextDouble())).ToBigInteger();
            long result = (new BigInteger(start) + (augend)).LongValue();
            if (!(result >= start))
                throw new InvalidOperationException("result>=start");
            if (!(result <= end))
                throw new InvalidOperationException("result<=end");
            return result;
        }
    }

    /// <summary>
    /// Returns a randomish big integer with {@code 1 .. maxBytes} storage.
    /// </summary>
    public static BigInteger NextBigInteger(Random random, int maxBytes)
    {
        int length = TestUtil.NextInt(random, 1, maxBytes);
        byte[] buffer = new byte[length];
        random.NextBytes(buffer);
        return NumberUtils.CreateBigInteger(buffer);
    }

    public static string RandomSimpleString(Random r, int maxLength)
    {
        return RandomSimpleString(r, 0, maxLength);
    }

    public static string RandomSimpleString(Random r, int minLength, int maxLength)
    {
        int end = NextInt(r, minLength, maxLength);
        if (end == 0)
        {
            // allow 0 length
            return "";
        }

        char[] buffer = new char[end];
        for (int i = 0; i < end; i++)
        {
            buffer[i] = (char)(TestUtil.NextInt(r, 'a', 'z'));
        }

        return new string (buffer, 0, end);
    }

    public static string RandomSimpleStringRange(Random r, char minChar, char maxChar, int maxLength)
    {
        int end = NextInt(r, 0, maxLength);
        if (end == 0)
        {
            // allow 0 length
            return "";
        }

        char[] buffer = new char[end];
        for (int i = 0; i < end; i++)
        {
            buffer[i] = (char)(TestUtil.NextInt(r, minChar, maxChar));
        }

        return new string (buffer, 0, end);
    }

    public static string RandomSimpleString(Random r)
    {
        return RandomSimpleString(r, 0, 10);
    }

    /// <summary>
    /// Returns random string, including full unicode range.
    /// </summary>
    public static string RandomUnicodeString(Random r)
    {
        return RandomUnicodeString(r, 20);
    }

    /// <summary>
    /// Returns a random string up to a certain length.
    /// </summary>
    public static string RandomUnicodeString(Random r, int maxLength)
    {
        int end = NextInt(r, 0, maxLength);
        if (end == 0)
        {
            // allow 0 length
            return "";
        }

        char[] buffer = new char[end];
        RandomFixedLengthUnicodeString(r, buffer, 0, buffer.Length);
        return new string (buffer, 0, end);
    }

    /// <summary>
    /// Fills provided char[] with valid random unicode code unit sequence.
    /// </summary>
    public static void RandomFixedLengthUnicodeString(Random random, char[] chars, int offset, int length)
    {
        int i = offset;
        int end = offset + length;
        while (i < end)
        {
            int t = random.NextInt(5);
            if (0 == t && i < length - 1)
            {
                // Make a surrogate pair
                // High surrogate
                chars[i++] = (char)(NextInt(random, 0xd800, 0xdbff));
                // Low surrogate
                chars[i++] = (char)(NextInt(random, 0xdc00, 0xdfff));
            }
            else if (t <= 1)
            {
                chars[i++] = (char)(random.NextInt(0x80));
            }
            else if (2 == t)
            {
                chars[i++] = (char)(NextInt(random, 0x80, 0x7ff));
            }
            else if (3 == t)
            {
                chars[i++] = (char)(NextInt(random, 0x800, 0xd7ff));
            }
            else if (4 == t)
            {
                chars[i++] = (char)(NextInt(random, 0xe000, 0xffff));
            }
        }
    }

    /// <summary>
    /// Returns a String that's "regexpish" (contains lots of operators typically found in regular
    /// expressions) If you call this enough times, you might get a valid regex!
    /// </summary>
    public static string RandomRegexpishString(Random r)
    {
        return RandomRegexpishString(r, 20);
    }

    /// <summary>
    /// Maximum recursion bound for '+' and '*' replacements in {@link #randomRegexpishString(Random,
    /// int)}.
    /// </summary>
    private static readonly int maxRecursionBound = 5;
    /// <summary>
    /// Operators for {@link #randomRegexpishString(Random, int)}.
    /// </summary>
    private static readonly IList<string> ops = DummyArrays.AsList(".", "?", "{0," + maxRecursionBound + "}", "{1," + maxRecursionBound + "}", "(", ")", "-", "[", "]", "|");
    /// <summary>
    /// Returns a String that's "regexpish" (contains lots of operators typically found in regular
    /// expressions) If you call this enough times, you might get a valid regex!
    /// 
    /// <p>Note: to avoid practically endless backtracking patterns we replace asterisk and plus
    /// operators with bounded repetitions. See LUCENE-4111 for more info.
    /// </summary>
    /// <param name = "maxLength">A hint about maximum length of the regexpish string. It may be exceeded by a
    ///     few characters.</param>
    public static string RandomRegexpishString(Random r, int maxLength)
    {
        StringBuilder regexp = new StringBuilder(maxLength);
        for (int i = NextInt(r, 0, maxLength); i > 0; i--)
        {
            if (r.NextBoolean())
            {
                regexp.Append((char)(RandomNumbers.RandomIntBetween(r, 'a', 'z')));
            }
            else
            {
                regexp.Append(RandomPicks.RandomFrom(r, ops));
            }
        }

        return regexp.ToString();
    }

    private static readonly string[] HTML_CHAR_ENTITIES = new[]
    {
        "AElig",
        "Aacute",
        "Acirc",
        "Agrave",
        "Alpha",
        "AMP",
        "Aring",
        "Atilde",
        "Auml",
        "Beta",
        "COPY",
        "Ccedil",
        "Chi",
        "Dagger",
        "Delta",
        "ETH",
        "Eacute",
        "Ecirc",
        "Egrave",
        "Epsilon",
        "Eta",
        "Euml",
        "Gamma",
        "GT",
        "Iacute",
        "Icirc",
        "Igrave",
        "Iota",
        "Iuml",
        "Kappa",
        "Lambda",
        "LT",
        "Mu",
        "Ntilde",
        "Nu",
        "OElig",
        "Oacute",
        "Ocirc",
        "Ograve",
        "Omega",
        "Omicron",
        "Oslash",
        "Otilde",
        "Ouml",
        "Phi",
        "Pi",
        "Prime",
        "Psi",
        "QUOT",
        "REG",
        "Rho",
        "Scaron",
        "Sigma",
        "THORN",
        "Tau",
        "Theta",
        "Uacute",
        "Ucirc",
        "Ugrave",
        "Upsilon",
        "Uuml",
        "Xi",
        "Yacute",
        "Yuml",
        "Zeta",
        "aacute",
        "acirc",
        "acute",
        "aelig",
        "agrave",
        "alefsym",
        "alpha",
        "amp",
        "and",
        "ang",
        "apos",
        "aring",
        "asymp",
        "atilde",
        "auml",
        "bdquo",
        "beta",
        "brvbar",
        "bull",
        "cap",
        "ccedil",
        "cedil",
        "cent",
        "chi",
        "circ",
        "clubs",
        "cong",
        "copy",
        "crarr",
        "cup",
        "curren",
        "dArr",
        "dagger",
        "darr",
        "deg",
        "delta",
        "diams",
        "divide",
        "eacute",
        "ecirc",
        "egrave",
        "empty",
        "emsp",
        "ensp",
        "epsilon",
        "equiv",
        "eta",
        "eth",
        "euml",
        "euro",
        "exist",
        "fnof",
        "forall",
        "frac12",
        "frac14",
        "frac34",
        "frasl",
        "gamma",
        "ge",
        "gt",
        "hArr",
        "harr",
        "hearts",
        "hellip",
        "iacute",
        "icirc",
        "iexcl",
        "igrave",
        "image",
        "infin",
        "int",
        "iota",
        "iquest",
        "isin",
        "iuml",
        "kappa",
        "lArr",
        "lambda",
        "lang",
        "laquo",
        "larr",
        "lceil",
        "ldquo",
        "le",
        "lfloor",
        "lowast",
        "loz",
        "lrm",
        "lsaquo",
        "lsquo",
        "lt",
        "macr",
        "mdash",
        "micro",
        "middot",
        "minus",
        "mu",
        "nabla",
        "nbsp",
        "ndash",
        "ne",
        "ni",
        "not",
        "notin",
        "nsub",
        "ntilde",
        "nu",
        "oacute",
        "ocirc",
        "oelig",
        "ograve",
        "oline",
        "omega",
        "omicron",
        "oplus",
        "or",
        "ordf",
        "ordm",
        "oslash",
        "otilde",
        "otimes",
        "ouml",
        "para",
        "part",
        "permil",
        "perp",
        "phi",
        "pi",
        "piv",
        "plusmn",
        "pound",
        "prime",
        "prod",
        "prop",
        "psi",
        "quot",
        "rArr",
        "radic",
        "rang",
        "raquo",
        "rarr",
        "rceil",
        "rdquo",
        "real",
        "reg",
        "rfloor",
        "rho",
        "rlm",
        "rsaquo",
        "rsquo",
        "sbquo",
        "scaron",
        "sdot",
        "sect",
        "shy",
        "sigma",
        "sigmaf",
        "sim",
        "spades",
        "sub",
        "sube",
        "sum",
        "sup",
        "sup1",
        "sup2",
        "sup3",
        "supe",
        "szlig",
        "tau",
        "there4",
        "theta",
        "thetasym",
        "thinsp",
        "thorn",
        "tilde",
        "times",
        "trade",
        "uArr",
        "uacute",
        "uarr",
        "ucirc",
        "ugrave",
        "uml",
        "upsih",
        "upsilon",
        "uuml",
        "weierp",
        "xi",
        "yacute",
        "yen",
        "yuml",
        "zeta",
        "zwj",
        "zwnj"
    };
    public static string RandomHtmlishString(Random random, int numElements)
    {
        int end = NextInt(random, 0, numElements);
        if (end == 0)
        {
            // allow 0 length
            return "";
        }

        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < end; i++)
        {
            int val = random.NextInt(25);
            switch (val)
            {
                case 0:
                    sb.Append("<p>");
                    break;
                case 1:
                {
                    sb.Append("<");
                    sb.Append("    ".Substring(NextInt(random, 0, 4)));
                    sb.Append(RandomSimpleString(random));
                    for (int j = 0; j < NextInt(random, 0, 10); ++j)
                    {
                        sb.Append(' ');
                        sb.Append(RandomSimpleString(random));
                        sb.Append(" ".Substring(NextInt(random, 0, 1)));
                        sb.Append('=');
                        sb.Append(" ".Substring(NextInt(random, 0, 1)));
                        sb.Append("\"".Substring(NextInt(random, 0, 1)));
                        sb.Append(RandomSimpleString(random));
                        sb.Append("\"".Substring(NextInt(random, 0, 1)));
                    }

                    sb.Append("    ".Substring(NextInt(random, 0, 4)));
                    sb.Append("/".Substring(NextInt(random, 0, 1)));
                    sb.Append(">".Substring(NextInt(random, 0, 1)));
                    break;
                }

                case 2:
                {
                    sb.Append("</");
                    sb.Append("    ".Substring(NextInt(random, 0, 4)));
                    sb.Append(RandomSimpleString(random));
                    sb.Append("    ".Substring(NextInt(random, 0, 4)));
                    sb.Append(">".Substring(NextInt(random, 0, 1)));
                    break;
                }

                case 3:
                    sb.Append(">");
                    break;
                case 4:
                    sb.Append("</p>");
                    break;
                case 5:
                    sb.Append("<!--");
                    break;
                case 6:
                    sb.Append("<!--#");
                    break;
                case 7:
                    sb.Append("<script><!-- f('");
                    break;
                case 8:
                    sb.Append("</script>");
                    break;
                case 9:
                    sb.Append("<?");
                    break;
                case 10:
                    sb.Append("?>");
                    break;
                case 11:
                    sb.Append("\"");
                    break;
                case 12:
                    sb.Append("\\\"");
                    break;
                case 13:
                    sb.Append("'");
                    break;
                case 14:
                    sb.Append("\\'");
                    break;
                case 15:
                    sb.Append("-->");
                    break;
                case 16:
                {
                    sb.Append("&");
                    switch (NextInt(random, 0, 2))
                    {
                        case 0:
                            sb.Append(RandomSimpleString(random));
                            break;
                        case 1:
                            sb.Append(HTML_CHAR_ENTITIES[random.NextInt(HTML_CHAR_ENTITIES.Length)]);
                            break;
                    }

                    sb.Append(";".Substring(NextInt(random, 0, 1)));
                    break;
                }

                case 17:
                {
                    sb.Append("&#");
                    if (0 == NextInt(random, 0, 1))
                    {
                        sb.Append(NextInt(random, 0, int.MaxValue - 1));
                        sb.Append(";".Substring(NextInt(random, 0, 1)));
                    }

                    break;
                }

                case 18:
                {
                    sb.Append("&#x");
                    if (0 == NextInt(random, 0, 1))
                    {
                        sb.Append(Convert.ToString(NextInt(random, 0, int.MaxValue - 1), 16));
                        sb.Append(";".Substring(NextInt(random, 0, 1)));
                    }

                    break;
                }

                case 19:
                    sb.Append(";");
                    break;
                case 20:
                    sb.Append(NextInt(random, 0, int.MaxValue - 1));
                    break;
                case 21:
                    sb.Append("\n");
                    break;
                case 22:
                    sb.Append("          ".Substring(NextInt(random, 0, 10)));
                    break;
                case 23:
                {
                    sb.Append("<");
                    if (0 == NextInt(random, 0, 3))
                    {
                        sb.Append("          ".Substring(NextInt(random, 1, 10)));
                    }

                    if (0 == NextInt(random, 0, 1))
                    {
                        sb.Append("/");
                        if (0 == NextInt(random, 0, 3))
                        {
                            sb.Append("          ".Substring(NextInt(random, 1, 10)));
                        }
                    }

                    switch (NextInt(random, 0, 3))
                    {
                        case 0:
                            sb.Append(RandomlyRecaseCodePoints(random, "script"));
                            break;
                        case 1:
                            sb.Append(RandomlyRecaseCodePoints(random, "style"));
                            break;
                        case 2:
                            sb.Append(RandomlyRecaseCodePoints(random, "br"));
                            break;
                    }

                    sb.Append(">".Substring(NextInt(random, 0, 1)));
                    break;
                }

                default:
                    sb.Append(RandomSimpleString(random));
                    break;
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Randomly upcases, downcases, or leaves intact each code point in the given string
    /// </summary>
    public static string RandomlyRecaseCodePoints(Random random, string str)
    {
        StringBuilder builder = new StringBuilder();
        int pos = 0;
        while (pos < str.Length)
        {
            int codePoint = str.CodePointAt(pos);
            pos += Character.CharCount(codePoint);
            switch (NextInt(random, 0, 2))
            {
                case 0:
                    builder.AppendCodePoint(Character.ToUpper(codePoint));
                    break;
                case 1:
                    builder.AppendCodePoint(Character.ToLower(codePoint));
                    break;
                case 2:
                    // leave intact
                    builder.AppendCodePoint(codePoint);
                    break;
            }
        }

        return builder.ToString();
    }

    private static readonly int[] blockStarts = new[]
    {
        0x0000,
        0x0080,
        0x0100,
        0x0180,
        0x0250,
        0x02B0,
        0x0300,
        0x0370,
        0x0400,
        0x0500,
        0x0530,
        0x0590,
        0x0600,
        0x0700,
        0x0750,
        0x0780,
        0x07C0,
        0x0800,
        0x0900,
        0x0980,
        0x0A00,
        0x0A80,
        0x0B00,
        0x0B80,
        0x0C00,
        0x0C80,
        0x0D00,
        0x0D80,
        0x0E00,
        0x0E80,
        0x0F00,
        0x1000,
        0x10A0,
        0x1100,
        0x1200,
        0x1380,
        0x13A0,
        0x1400,
        0x1680,
        0x16A0,
        0x1700,
        0x1720,
        0x1740,
        0x1760,
        0x1780,
        0x1800,
        0x18B0,
        0x1900,
        0x1950,
        0x1980,
        0x19E0,
        0x1A00,
        0x1A20,
        0x1B00,
        0x1B80,
        0x1C00,
        0x1C50,
        0x1CD0,
        0x1D00,
        0x1D80,
        0x1DC0,
        0x1E00,
        0x1F00,
        0x2000,
        0x2070,
        0x20A0,
        0x20D0,
        0x2100,
        0x2150,
        0x2190,
        0x2200,
        0x2300,
        0x2400,
        0x2440,
        0x2460,
        0x2500,
        0x2580,
        0x25A0,
        0x2600,
        0x2700,
        0x27C0,
        0x27F0,
        0x2800,
        0x2900,
        0x2980,
        0x2A00,
        0x2B00,
        0x2C00,
        0x2C60,
        0x2C80,
        0x2D00,
        0x2D30,
        0x2D80,
        0x2DE0,
        0x2E00,
        0x2E80,
        0x2F00,
        0x2FF0,
        0x3000,
        0x3040,
        0x30A0,
        0x3100,
        0x3130,
        0x3190,
        0x31A0,
        0x31C0,
        0x31F0,
        0x3200,
        0x3300,
        0x3400,
        0x4DC0,
        0x4E00,
        0xA000,
        0xA490,
        0xA4D0,
        0xA500,
        0xA640,
        0xA6A0,
        0xA700,
        0xA720,
        0xA800,
        0xA830,
        0xA840,
        0xA880,
        0xA8E0,
        0xA900,
        0xA930,
        0xA960,
        0xA980,
        0xAA00,
        0xAA60,
        0xAA80,
        0xABC0,
        0xAC00,
        0xD7B0,
        0xE000,
        0xF900,
        0xFB00,
        0xFB50,
        0xFE00,
        0xFE10,
        0xFE20,
        0xFE30,
        0xFE50,
        0xFE70,
        0xFF00,
        0xFFF0,
        0x10000,
        0x10080,
        0x10100,
        0x10140,
        0x10190,
        0x101D0,
        0x10280,
        0x102A0,
        0x10300,
        0x10330,
        0x10380,
        0x103A0,
        0x10400,
        0x10450,
        0x10480,
        0x10800,
        0x10840,
        0x10900,
        0x10920,
        0x10A00,
        0x10A60,
        0x10B00,
        0x10B40,
        0x10B60,
        0x10C00,
        0x10E60,
        0x11080,
        0x12000,
        0x12400,
        0x13000,
        0x1D000,
        0x1D100,
        0x1D200,
        0x1D300,
        0x1D360,
        0x1D400,
        0x1F000,
        0x1F030,
        0x1F100,
        0x1F200,
        0x20000,
        0x2A700,
        0x2F800,
        0xE0000,
        0xE0100,
        0xF0000,
        0x100000
    };
    private static readonly int[] blockEnds = new[]
    {
        0x007F,
        0x00FF,
        0x017F,
        0x024F,
        0x02AF,
        0x02FF,
        0x036F,
        0x03FF,
        0x04FF,
        0x052F,
        0x058F,
        0x05FF,
        0x06FF,
        0x074F,
        0x077F,
        0x07BF,
        0x07FF,
        0x083F,
        0x097F,
        0x09FF,
        0x0A7F,
        0x0AFF,
        0x0B7F,
        0x0BFF,
        0x0C7F,
        0x0CFF,
        0x0D7F,
        0x0DFF,
        0x0E7F,
        0x0EFF,
        0x0FFF,
        0x109F,
        0x10FF,
        0x11FF,
        0x137F,
        0x139F,
        0x13FF,
        0x167F,
        0x169F,
        0x16FF,
        0x171F,
        0x173F,
        0x175F,
        0x177F,
        0x17FF,
        0x18AF,
        0x18FF,
        0x194F,
        0x197F,
        0x19DF,
        0x19FF,
        0x1A1F,
        0x1AAF,
        0x1B7F,
        0x1BBF,
        0x1C4F,
        0x1C7F,
        0x1CFF,
        0x1D7F,
        0x1DBF,
        0x1DFF,
        0x1EFF,
        0x1FFF,
        0x206F,
        0x209F,
        0x20CF,
        0x20FF,
        0x214F,
        0x218F,
        0x21FF,
        0x22FF,
        0x23FF,
        0x243F,
        0x245F,
        0x24FF,
        0x257F,
        0x259F,
        0x25FF,
        0x26FF,
        0x27BF,
        0x27EF,
        0x27FF,
        0x28FF,
        0x297F,
        0x29FF,
        0x2AFF,
        0x2BFF,
        0x2C5F,
        0x2C7F,
        0x2CFF,
        0x2D2F,
        0x2D7F,
        0x2DDF,
        0x2DFF,
        0x2E7F,
        0x2EFF,
        0x2FDF,
        0x2FFF,
        0x303F,
        0x309F,
        0x30FF,
        0x312F,
        0x318F,
        0x319F,
        0x31BF,
        0x31EF,
        0x31FF,
        0x32FF,
        0x33FF,
        0x4DBF,
        0x4DFF,
        0x9FFF,
        0xA48F,
        0xA4CF,
        0xA4FF,
        0xA63F,
        0xA69F,
        0xA6FF,
        0xA71F,
        0xA7FF,
        0xA82F,
        0xA83F,
        0xA87F,
        0xA8DF,
        0xA8FF,
        0xA92F,
        0xA95F,
        0xA97F,
        0xA9DF,
        0xAA5F,
        0xAA7F,
        0xAADF,
        0xABFF,
        0xD7AF,
        0xD7FF,
        0xF8FF,
        0xFAFF,
        0xFB4F,
        0xFDFF,
        0xFE0F,
        0xFE1F,
        0xFE2F,
        0xFE4F,
        0xFE6F,
        0xFEFF,
        0xFFEF,
        0xFFFF,
        0x1007F,
        0x100FF,
        0x1013F,
        0x1018F,
        0x101CF,
        0x101FF,
        0x1029F,
        0x102DF,
        0x1032F,
        0x1034F,
        0x1039F,
        0x103DF,
        0x1044F,
        0x1047F,
        0x104AF,
        0x1083F,
        0x1085F,
        0x1091F,
        0x1093F,
        0x10A5F,
        0x10A7F,
        0x10B3F,
        0x10B5F,
        0x10B7F,
        0x10C4F,
        0x10E7F,
        0x110CF,
        0x123FF,
        0x1247F,
        0x1342F,
        0x1D0FF,
        0x1D1FF,
        0x1D24F,
        0x1D35F,
        0x1D37F,
        0x1D7FF,
        0x1F02F,
        0x1F09F,
        0x1F1FF,
        0x1F2FF,
        0x2A6DF,
        0x2B73F,
        0x2FA1F,
        0xE007F,
        0xE01EF,
        0xFFFFF,
        0x10FFFF
    };
    /// <summary>
    /// Returns random string of length between 0-20 codepoints, all codepoints within the same unicode
    /// block.
    /// </summary>
    public static string RandomRealisticUnicodeString(Random r)
    {
        return RandomRealisticUnicodeString(r, 20);
    }

    /// <summary>
    /// Returns random string of length up to maxLength codepoints , all codepoints within the same
    /// unicode block.
    /// </summary>
    public static string RandomRealisticUnicodeString(Random r, int maxLength)
    {
        return RandomRealisticUnicodeString(r, 0, maxLength);
    }

    /// <summary>
    /// Returns random string of length between min and max codepoints, all codepoints within the same
    /// unicode block.
    /// </summary>
    public static string RandomRealisticUnicodeString(Random r, int minLength, int maxLength)
    {
        int end = NextInt(r, minLength, maxLength);
        int block = r.NextInt(blockStarts.Length);
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < end; i++)
            sb.AppendCodePoint(NextInt(r, blockStarts[block], blockEnds[block]));
        return sb.ToString();
    }

    /// <summary>
    /// Returns random string, with a given UTF-8 byte length
    /// </summary>
    public static string RandomFixedByteLengthUnicodeString(Random r, int length)
    {
        char[] buffer = new char[length * 3];
        int bytes = length;
        int i = 0;
        for (; i < buffer.Length && bytes != 0; i++)
        {
            int t;
            if (bytes >= 4)
            {
                t = r.NextInt(5);
            }
            else if (bytes == 3)
            {
                t = r.NextInt(4);
            }
            else if (bytes == 2)
            {
                t = r.NextInt(2);
            }
            else
            {
                t = 0;
            }

            if (t == 0)
            {
                buffer[i] = (char)(r.NextInt(0x80));
                bytes--;
            }
            else if (1 == t)
            {
                buffer[i] = (char)(NextInt(r, 0x80, 0x7ff));
                bytes -= 2;
            }
            else if (2 == t)
            {
                buffer[i] = (char)(NextInt(r, 0x800, 0xd7ff));
                bytes -= 3;
            }
            else if (3 == t)
            {
                buffer[i] = (char)(NextInt(r, 0xe000, 0xffff));
                bytes -= 3;
            }
            else if (4 == t)
            {
                // Make a surrogate pair
                // High surrogate
                buffer[i++] = (char)(NextInt(r, 0xd800, 0xdbff));
                // Low surrogate
                buffer[i] = (char)(NextInt(r, 0xdc00, 0xdfff));
                bytes -= 4;
            }
        }

        return new string (buffer, 0, i);
    }

    /// <summary>
    /// Returns a random binary term.
    /// </summary>
    public static BytesRef RandomBinaryTerm(Random r)
    {
        return RandomBinaryTerm(r, r.NextInt(15));
    }

    /// <summary>
    /// Returns a random binary with a given length
    /// </summary>
    public static BytesRef RandomBinaryTerm(Random r, int length)
    {
        BytesRef b = new BytesRef(length);
        r.NextBytes(b.bytes);
        b.length = length;
        return b;
    }

    /// <summary>
    /// Return a Codec that can read any of the default codecs and formats, but always writes in the
    /// specified format.
    /// </summary>
    public static Codec AlwaysPostingsFormat(PostingsFormat format)
    {
        // TODO: we really need for postings impls etc to announce themselves
        // (and maybe their params, too) to infostream on flush and merge.
        // otherwise in a real debugging situation we won't know whats going on!
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("forcing postings format to:" + format);
        }

        return new AnonymousAssertingCodec(format);
    }

    private sealed class AnonymousAssertingCodec : AssertingCodec
    {
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            return format;
        }

        private readonly PostingsFormat format;
        public AnonymousAssertingCodec(PostingsFormat format)
        {
            this.format = format;
        }
    }

    /// <summary>
    /// Return a Codec that can read any of the default codecs and formats, but always writes in the
    /// specified format.
    /// </summary>
    public static Codec AlwaysDocValuesFormat(DocValuesFormat format)
    {
        // TODO: we really need for docvalues impls etc to announce themselves
        // (and maybe their params, too) to infostream on flush and merge.
        // otherwise in a real debugging situation we won't know whats going on!
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("TestUtil: forcing docvalues format to:" + format);
        }

        return new AnonymousAssertingCodec1(format);
    }

    private sealed class AnonymousAssertingCodec1 : AssertingCodec
    {
        public override DocValuesFormat GetDocValuesFormatForField(string field)
        {
            return format;
        }

        private readonly DocValuesFormat format;
        public AnonymousAssertingCodec1(DocValuesFormat format)
        {
            this.format = format;
        }
    }

    /// <summary>
    /// Return a Codec that can read any of the default codecs and formats, but always writes in the
    /// specified format.
    /// </summary>
    public static Codec AlwaysKnnVectorsFormat(KnnVectorsFormat format)
    {
        // TODO: we really need for knn vectors impls etc to announce themselves
        // (and maybe their params, too) to infostream on flush and merge.
        // otherwise in a real debugging situation we won't know whats going on!
        if (LuceneTestCase.VERBOSE)
        {
            DummySystem.@out.Println("TestUtil: forcing knn vectors format to:" + format);
        }

        return new AnonymousAssertingCodec2(format);
    }

    private sealed class AnonymousAssertingCodec2 : AssertingCodec
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return format;
        }

        private readonly KnnVectorsFormat format;
        public AnonymousAssertingCodec2(KnnVectorsFormat format)
        {
            this.format = format;
        }
    }

    /// <summary>
    /// Returns the actual default codec (e.g. LuceneMNCodec) for this version of Lucene. This may be
    /// different from {@link Codec#getDefault()} because that is randomized.
    /// </summary>
    public static Codec GetDefaultCodec()
    {
        return new Lucene104Codec();
    }

    /// <summary>
    /// Returns the actual default codec (e.g. LuceneMNCodec) for this version of Lucene. This may be
    /// different from {@link Codec#getDefault()} because that is randomized.
    /// </summary>
    public static Codec GetDefaultCodec(bool shouldUseCfs)
    {
        Codec codec = GetDefaultCodec();
        codec.CompoundFormat().SetShouldUseCompoundFile(shouldUseCfs);
        return codec;
    }

    /// <summary>
    /// Returns the actual default postings format (e.g. LuceneMNPostingsFormat) for this version of
    /// Lucene.
    /// </summary>
    public static PostingsFormat GetDefaultPostingsFormat()
    {
        return new Lucene104PostingsFormat();
    }

    /// <summary>
    /// Returns the actual default postings format (e.g. LuceneMNPostingsFormat) for this version of
    /// Lucene.
    /// </summary>
    /// <remarks>@lucene.internal this may disappear at any time</remarks>
    public static PostingsFormat GetDefaultPostingsFormat(int minItemsPerBlock, int maxItemsPerBlock)
    {
        return new Lucene104PostingsFormat(minItemsPerBlock, maxItemsPerBlock);
    }

    /// <summary>
    /// Returns a random postings format that supports term ordinals
    /// </summary>
    public static PostingsFormat GetPostingsFormatWithOrds(Random r)
    {
        switch (r.NextInt(2))
        {
            case 0:
                return new LuceneFixedGap();
            case 1:
                return new BlockTreeOrdsPostingsFormat();
            default:
                throw new InvalidOperationException();
                break;
        }
    }

    /// <summary>
    /// Returns the actual default docvalues format (e.g. LuceneMNDocValuesFormat) for this version of
    /// Lucene.
    /// </summary>
    public static DocValuesFormat GetDefaultDocValuesFormat()
    {
        return new Lucene90DocValuesFormat();
    }

    // TODO: generalize all 'test-checks-for-crazy-codecs' to
    // annotations (LUCENE-3489)
    public static string GetPostingsFormat(string field)
    {
        return GetPostingsFormat(Codec.GetDefault(), field);
    }

    public static string GetPostingsFormat(Codec codec, string field)
    {
        PostingsFormat p = codec.PostingsFormat();
        if (p is PerFieldPostingsFormat)
        {
            return ((PerFieldPostingsFormat)(p)).GetPostingsFormatForField(field).GetName();
        }
        else
        {
            return p.GetName();
        }
    }

    public static string GetDocValuesFormat(string field)
    {
        return GetDocValuesFormat(Codec.GetDefault(), field);
    }

    public static string GetDocValuesFormat(Codec codec, string field)
    {
        DocValuesFormat f = codec.DocValuesFormat();
        if (f is PerFieldDocValuesFormat)
        {
            return ((PerFieldDocValuesFormat)(f)).GetDocValuesFormatForField(field).GetName();
        }
        else
        {
            return f.GetName();
        }
    }

    // TODO: remove this, push this test to Lucene40/Lucene42 codec tests
    public static bool FieldSupportsHugeBinaryDocValues(string field)
    {
        string dvFormat = GetDocValuesFormat(field);
        if (dvFormat.Equals("Lucene40") || dvFormat.Equals("Lucene42"))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Returns the actual default vector format (e.g. LuceneMNKnnVectorsFormat) for this version of
    /// Lucene.
    /// </summary>
    public static KnnVectorsFormat GetDefaultKnnVectorsFormat()
    {
        return new Lucene99HnswVectorsFormat(DEFAULT_MAX_CONN, DEFAULT_BEAM_WIDTH, 0);
    }

    public static bool AnyFilesExceptWriteLock(Lucene.Store.Directory dir)
    {
        string[] files = dir.ListAll();
        if (files.Length > 1 || (files.Length == 1 && !files[0].Equals("write.lock")))
        {
            return true;
        }
        else
        {
            return false;
        }
    }

    public static void AddIndexesSlowly(Lucene.Index.IndexWriter writer, params Lucene.Index.DirectoryReader[] readers)
    {
        IList<CodecReader> leaves = new List<CodecReader>();
        foreach (Lucene.Index.DirectoryReader reader in readers)
        {
            foreach (LeafReaderContext context in reader.Leaves())
            {
                leaves.Add(SlowCodecReaderWrapper.Wrap(context.Reader()));
            }
        }

        writer.AddIndexes(leaves.ToArray());
    }

    /// <summary>
    /// just tries to configure things to keep the open file count lowish
    /// </summary>
    public static void ReduceOpenFiles(Lucene.Index.IndexWriter w)
    {
        // keep number of open files lowish
        MergePolicy mp = w.GetConfig().GetMergePolicy();
        w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(true);
        if (mp is LogMergePolicy lmp)
        {
            lmp.SetMergeFactor(Math.Min(5, lmp.GetMergeFactor()));
        }
        else if (mp is TieredMergePolicy tmp)
        {
            tmp.SetSegmentsPerTier(Math.Min(5, tmp.GetSegmentsPerTier()));
        }

        MergeScheduler ms = w.GetConfig().GetMergeScheduler();
        if (ms is ConcurrentMergeScheduler)
        {
            // wtf... shouldn't it be even lower since it's 1 by default?!?!
            ((ConcurrentMergeScheduler)(ms)).SetMaxMergesAndThreads(3, 2);
        }
    }

    /// <summary>
    /// Checks some basic behaviour of an AttributeImpl
    /// </summary>
    /// <param name = "reflectedValues">contains a map with "AttributeClass#key" as values</param>
    public static void AssertAttributeReflection<T>(AttributeImpl att, IDictionary<string, T> reflectedValues)
        where T: class
    {
        IDictionary<string, T> map = new Dictionary<string, T>();
        att.ReflectWith(((attClass, key, value) => map.Put(attClass.GetName() + '#' + key,(T) value)));
        DummyAssert.AssertEquals("Reflection does not produce same map", reflectedValues, map);
    }  /// <summary>
       /// Checks some basic behaviour of an AttributeImpl
       /// </summary>
       /// <param name = "reflectedValues">contains a map with "AttributeClass#key" as values</param>
    public static void AssertAttributeReflection<T>(AttributeImpl att, IDictionary<string, T> reflectedValues, T? dummy = null)
        where T : struct
    {
        IDictionary<string, T> map = new Dictionary<string, T>();
        att.ReflectWith(((attClass, key, value) => map.Put(attClass.GetName() + '#' + key, (T)value)));
        DummyAssert.AssertEquals("Reflection does not produce same map", reflectedValues, map);
    }

    /// <summary>
    /// Assert that the given {@link TopDocs} have the same top docs and consistent hit counts.
    /// </summary>
    public static void AssertConsistent(TopDocs expected, TopDocs actual)
    {
        DummyAssert.AssertEquals("wrong total hits", expected.totalHits.value == 0, actual.totalHits.value == 0);
        if (expected.totalHits.relation== TotalHits.Relation.EQUAL_TO)
        {
            if (actual.totalHits.relation == TotalHits.Relation.EQUAL_TO)
            {
                AssertThat("wrong total hits", actual.totalHits.value, EqualTo(expected.totalHits.value));
            }
            else
            {
                AssertThat("wrong total hits", actual.totalHits.value, LessThanOrEqualTo(expected.totalHits.value));
            }
        }
        else if (actual.totalHits.relation == TotalHits.Relation.EQUAL_TO)
        {
            AssertThat("wrong total hits", actual.totalHits.value, GreaterThanOrEqualTo(expected.totalHits.value));
        }

        AssertThat("wrong hit count", actual.scoreDocs, ArrayWithSize<ScoreDoc>(expected.scoreDocs.Length));
        for (int hitIDX = 0; hitIDX < expected.scoreDocs.Length; hitIDX++)
        {
            ScoreDoc expectedSD = expected.scoreDocs[hitIDX];
            ScoreDoc actualSD = actual.scoreDocs[hitIDX];
            AssertThat("wrong hit docID", actualSD.doc, EqualTo(expectedSD.doc));
            DummyAssert.AssertEquals("wrong hit score", expectedSD.score, actualSD.score, 0.0);
            if (expectedSD is FieldDoc)
            {
                AssertThat(actualSD, InstanceOf(typeof(FieldDoc)));
                DummyAssert.AssertArrayEquals("wrong sort field values", ((FieldDoc)(expectedSD)).fields, ((FieldDoc)(actualSD)).fields);
            }
            else
            {
                AssertThat(actualSD, Not(InstanceOf(typeof(FieldDoc))));
            }
        }
    }

    // NOTE: this is likely buggy, and cannot clone fields
    // with tokenStreamValues, etc.  Use at your own risk!!
    // TODO: is there a pre-existing way to do this!!!
    public static Lucene.Document.Document CloneDocument(Lucene.Document.Document doc1)
    {
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        foreach (IndexableField f in doc1.GetFields())
        {
            Lucene.Document.Field field1 = (Lucene.Document.Field)(f);
            Lucene.Document.Field field2;
            DocValuesType dvType = field1.FieldType().DocValuesType();
            int dimCount = field1.FieldType().PointDimensionCount();
            if (f is KeywordField)
            {
                field2 = new KeywordField(f.Name(), f.StringValue(), f.FieldType().IsStored ? Field.Store.YES : Field.Store.NO);
            }
            else if (f is IntField)
            {
                field2 = new IntField(f.Name(), f.NumericValue().IntValue(), f.FieldType().IsStored ? Field.Store.YES : Field.Store.NO);
            }
            else if (dvType != DocValuesType.NONE)
            {
                switch (dvType)
                {
                    case DocValuesType.NUMERIC:
                        field2 = new NumericDocValuesField(field1.Name(), field1.NumericValue().LongValue());
                        break;
                    case DocValuesType.BINARY:
                        field2 = new BinaryDocValuesField(field1.Name(), field1.BinaryValue());
                        break;
                    case DocValuesType.SORTED:
                        field2 = new SortedDocValuesField(field1.Name(), field1.BinaryValue());
                        break;
                    case DocValuesType.NONE:
                    case DocValuesType.SORTED_SET:
                    case DocValuesType.SORTED_NUMERIC:
                    default:
                        throw new InvalidOperationException("unknown Type: " + dvType);
                        break;
                }
            }
            else if (dimCount != 0)
            {
                BytesRef br = field1.BinaryValue();
                byte[] bytes = new byte[br.length];
                Array.Copy(br.bytes, br.offset, bytes, 0, br.length);
                field2 = new BinaryPoint(field1.Name(), bytes, field1.FieldType());
            }
            else
            {
                field2 = new Lucene.Document.Field(field1.Name(), field1.StringValue(), field1.FieldType());
            }

            doc2.Add(field2);
        }

        return doc2;
    }

    // Returns a DocsEnum, but randomly sometimes uses a
    // DocsAndFreqsEnum, DocsAndPositionsEnum.  Returns null
    // if field/term doesn't exist:
    public static PostingsEnum Docs(Random random, IndexReader r, string field, BytesRef term, PostingsEnum reuse, int flags)
    {
        Terms terms = MultiTerms.GetTerms(r, field);
        if (terms == null)
        {
            return null;
        }

        Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
        if (!termsEnum.SeekExact(term))
        {
            return null;
        }

        return Docs(random, termsEnum, reuse, flags);
    }

    // Returns a PostingsEnum with random features available
    public static PostingsEnum Docs(Random random, Lucene.Index.TermsEnum termsEnum, PostingsEnum reuse, int flags)
    {
        // TODO: simplify this method? it would be easier to randomly either use the flags passed, or do
        // the random selection,
        // FREQS should be part fo the random selection instead of outside on its own?
        if (random.NextBoolean())
        {
            if (random.NextBoolean())
            {
                int posFlags;
                switch (random.NextInt(4))
                {
                    case 0:
                        posFlags = PostingsEnum.POSITIONS;
                        break;
                    case 1:
                        posFlags = PostingsEnum.OFFSETS;
                        break;
                    case 2:
                        posFlags = PostingsEnum.PAYLOADS;
                        break;
                    default:
                        posFlags = PostingsEnum.ALL;
                        break;
                }

                return termsEnum.Postings(null, posFlags);
            }

            flags |= PostingsEnum.FREQS;
        }

        return termsEnum.Postings(reuse, flags);
    }

    public static ICharSequence StringToCharSequence(string @string, Random random)
    {
        return BytesToCharSequence(new BytesRef(@string), random);
    }

    public static ICharSequence BytesToCharSequence(BytesRef @ref, Random random)
    {
        switch (random.NextInt(5))
        {
            case 4:
                char[] chars = new char[@ref.length];
                int len = UnicodeUtil.UTF8toUTF16(@ref.bytes, @ref.offset, @ref.length, chars);
                return new CharsRef(chars, 0, len);
            case 3:
                return CharBuffer.Wrap(@ref.Utf8ToString());
            default:
                return CharBuffer.Wrap(@ref.Utf8ToString());
                break;
        }
    }

    /// <summary>
    /// Shutdown {@link ExecutorService} and wait for its.
    /// </summary>
    public static void ShutdownExecutorService(ExecutorService ex)
    {
        if (ex != null)
        {
            try
            {
                ex.Shutdown();
                ex.AwaitTermination(1, TimeUnit.SECONDS);
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                // Just report it on the syserr.
                DummySystem.err.Println("Could not properly close executor service.");
                e.PrintStackTrace(DummySystem.err);
            }
        }
    }

    /// <summary>
    /// Returns a valid (compiling) Pattern instance with random stuff inside. Be careful when applying
    /// random patterns to longer strings as certain types of patterns may explode into exponential
    /// times in backtracking implementations (such as Java's).
    /// </summary>
    public static Regex RandomPattern(Random random)
    {
        string nonBmpString = "AB𠀀C";
        while (true)
        {
            try
            {
                Regex p = new Regex(TestUtil.RandomRegexpishString(random), RegexOptions.Compiled);
                string replacement = null;
                // ignore bugs in Sun's regex impl
                try
                {
                    replacement = p.Matcher(nonBmpString).ReplaceAll("_");
                }
                catch (StringIndexOutOfBoundsException _)
                {
                    DummySystem.@out.Println("WARNING: your jdk is buggy!");
                    DummySystem.@out.Println("Pattern.compile(\"" + p.Pattern() + "\").matcher(\"AB\\uD840\\uDC00C\").replaceAll(\"_\"); should not throw IndexOutOfBounds!");
                }

                // Make sure the result of applying the pattern to a string with extended
                // unicode characters is a valid utf16 string. See LUCENE-4078 for discussion.
                if (replacement != null && UnicodeUtil.ValidUTF16String(CharBuffer.Wrap(replacement)))
                {
                    return p;
                }
            }
            catch (PatternSyntaxException _)
            {
            }
        }
    }

    public static string RandomAnalysisString(Random random, int maxLength, bool simple)
    {
        if (!(maxLength >= 0))
            throw new InvalidOperationException("maxLength>=0");
        // sometimes just a purely random string
        if (random.NextInt(31) == 0)
        {
            return RandomSubString(random, random.NextInt(maxLength), simple);
        }

        // otherwise, try to make it more realistic with 'words' since most tests use MockTokenizer
        // first decide how big the string will really be: 0..n
        maxLength = random.NextInt(maxLength);
        int avgWordLength = TestUtil.NextInt(random, 3, 8);
        StringBuilder sb = new StringBuilder();
        while (sb.Length < maxLength)
        {
            if (sb.Length > 0)
            {
                sb.Append(' ');
            }

            int wordLength = -1;
            while (wordLength < 0)
            {
                wordLength = (int)((random.NextGaussian() * 3 + avgWordLength));
            }

            wordLength = Math.Min(wordLength, maxLength - sb.Length);
            sb.Append(RandomSubString(random, wordLength, simple));
        }

        return sb.ToString();
    }

    public static string RandomSubString(Random random, int wordLength, bool simple)
    {
        random = LuceneTestCase.NonAssertingRandom(random);
        if (wordLength == 0)
        {
            return "";
        }

        int evilness = TestUtil.NextInt(random, 0, 20);
        StringBuilder sb = new StringBuilder();
        while (sb.Length < wordLength)
        {
            if (simple)
            {
                sb.Append(random.NextBoolean() ? TestUtil.RandomSimpleString(random, wordLength) : TestUtil.RandomHtmlishString(random, wordLength));
            }
            else
            {
                if (evilness < 10)
                {
                    sb.Append(TestUtil.RandomSimpleString(random, wordLength));
                }
                else if (evilness < 15)
                {
                    // we should always get wordLength back!
                    if (!(sb.Length == 0))
                        throw new InvalidOperationException("sb.IsEmpty()");
                    sb.Append(TestUtil.RandomRealisticUnicodeString(random, wordLength, wordLength));
                }
                else if (evilness == 16)
                {
                    sb.Append(TestUtil.RandomHtmlishString(random, wordLength));
                }
                else if (evilness == 17)
                {
                    // gives a lot of punctuation
                    sb.Append(TestUtil.RandomRegexpishString(random, wordLength));
                }
                else
                {
                    sb.Append(TestUtil.RandomUnicodeString(random, wordLength));
                }
            }
        }

        if (sb.Length > wordLength)
        {
            sb.SetLength(wordLength);
            if (Char.IsHighSurrogate(sb[(wordLength - 1)]))
            {
                sb.SetLength(wordLength - 1);
            }
        }

        if (random.NextInt(17) == 0)
        {
            // mix up case
            string mixedUp = TestUtil.RandomlyRecaseCodePoints(random, sb.ToString());
            if (!(mixedUp.Length == sb.Length))
                throw new InvalidOperationException("mixedUp.Length()==sb.Length()");
            return mixedUp;
        }
        else
        {
            return sb.ToString();
        }
    }

    /// <summary>
    /// For debugging: tries to include br.utf8ToString(), but if that fails (because it's not valid
    /// utf8, which is fine!), just use ordinary toString.
    /// </summary>
    public static string BytesRefToString(BytesRef br)
    {
        if (br == null)
        {
            return "(null)";
        }
        else
        {
            try
            {
                return br.Utf8ToString() + " " + br;
            }
            catch (InvalidOperationException _)
            {
                // If BytesRef isn't actually UTF8, or it's e.g. a
                // prefix of UTF8 that ends mid-unicode-char, we
                // fall back to hex:
                return br.ToString();
            }
            catch (ArgumentException _)
            {
                // If BytesRef isn't actually UTF8, or it's e.g. a
                // prefix of UTF8 that ends mid-unicode-char, we
                // fall back to hex:
                return br.ToString();
            }
        }
    }

    /// <summary>
    /// Returns a copy of the source directory, with file contents stored in RAM.
    /// </summary>
    public static Lucene.Store.Directory RamCopyOf(Lucene.Store.Directory dir)
    {
        Lucene.Store.Directory ram = new ByteBuffersDirectory();
        foreach (string file in dir.ListAll())
        {
            if (file.StartsWith(IndexFileNames.SEGMENTS, StringComparison.Ordinal) || IndexFileNames.CODEC_FILE_PATTERN.Matcher(file).Matches())
            {
                ram.CopyFrom(dir, file, file, IOContext.DEFAULT);
            }
        }

        return ram;
    }

    public static bool HasWindowsFS(Lucene.Store.Directory dir)
    {
        dir = FilterDirectory.Unwrap(dir);
        if (dir is FSDirectory)
        {
            System.IO.FileSystemInfo path = ((FSDirectory)(dir)).GetDirectory();
            FileSystem fs = path.GetFileSystem();
            while (fs is FilterFileSystem)
            {
                FilterFileSystem ffs = (FilterFileSystem)(fs);
                if (ffs.Provider() is WindowsFS)
                {
                    return true;
                }

                fs = ffs.GetDelegate();
            }
        }

        return false;
    }

    public static bool HasWindowsFS(System.IO.FileSystemInfo path)
    {
        FileSystem fs = path.GetFileSystem();
        while (fs is FilterFileSystem)
        {
            FilterFileSystem ffs = (FilterFileSystem)(fs);
            if (ffs.Provider() is WindowsFS)
            {
                return true;
            }

            fs = ffs.GetDelegate();
        }

        return false;
    }

    public static bool HasVirusChecker(Lucene.Store.Directory dir)
    {
        dir = FilterDirectory.Unwrap(dir);
        if (dir is FSDirectory)
        {
            return HasVirusChecker(((FSDirectory)(dir)).GetDirectory());
        }
        else
        {
            return false;
        }
    }

    public static bool HasVirusChecker(System.IO.FileSystemInfo path)
    {
        FileSystem fs = path.GetFileSystem();
        while (fs is FilterFileSystem)
        {
            FilterFileSystem ffs = (FilterFileSystem)(fs);
            if (ffs.Provider() is VirusCheckingFS)
            {
                return true;
            }

            fs = ffs.GetDelegate();
        }

        return false;
    }

    /// <summary>
    /// Returns true if VirusCheckingFS is in use and was in fact already enabled
    /// </summary>
    public static bool DisableVirusChecker(Lucene.Store.Directory @in)
    {
        Lucene.Store.Directory dir = FilterDirectory.Unwrap(@in);
        if (dir is FSDirectory)
        {
            FileSystem fs = ((FSDirectory)(dir)).GetDirectory().GetFileSystem();
            while (fs is FilterFileSystem)
            {
                FilterFileSystem ffs = (FilterFileSystem)(fs);
                if (ffs.Provider() is VirusCheckingFS)
                {
                    VirusCheckingFS vfs = (VirusCheckingFS)(ffs.Provider());
                    bool isEnabled = vfs.IsEnabled();
                    vfs.Disable();
                    return isEnabled;
                }

                fs = ffs.GetDelegate();
            }
        }

        return false;
    }

    public static void EnableVirusChecker(Lucene.Store.Directory @in)
    {
        Lucene.Store.Directory dir = FilterDirectory.Unwrap(@in);
        if (dir is FSDirectory)
        {
            FileSystem fs = ((FSDirectory)(dir)).GetDirectory().GetFileSystem();
            while (fs is FilterFileSystem)
            {
                FilterFileSystem ffs = (FilterFileSystem)(fs);
                if (ffs.Provider() is VirusCheckingFS)
                {
                    VirusCheckingFS vfs = (VirusCheckingFS)(ffs.Provider());
                    vfs.Enable();
                    return;
                }

                fs = ffs.GetDelegate();
            }
        }
    }
}