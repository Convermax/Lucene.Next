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

namespace Lucene.Util;
public sealed class Constants
{
    // can't construct
    private Constants()
    {
    }

    private static readonly string UNKNOWN = "Unknown";
    /// <summary>
    /// JVM vendor info.
    /// </summary>
    public static readonly string JVM_VENDOR = GetSysProp("java.vm.vendor", UNKNOWN);
    /// <summary>
    /// JVM vendor name.
    /// </summary>
    public static readonly string JVM_NAME = GetSysProp("java.vm.name", UNKNOWN);
    /// <summary>
    /// The value of <code>System.getProperty("os.name")</code>. *
    /// </summary>
    public static readonly string OS_NAME = GetSysProp("os.name", UNKNOWN);
    /// <summary>
    /// True iff running on Linux.
    /// </summary>
    public static readonly bool LINUX = OS_NAME.StartsWith("Linux");
    /// <summary>
    /// True iff running on Windows.
    /// </summary>
    public static readonly bool WINDOWS = OS_NAME.StartsWith("Windows");
    /// <summary>
    /// True iff running on SunOS.
    /// </summary>
    public static readonly bool SUN_OS = OS_NAME.StartsWith("SunOS");
    /// <summary>
    /// True iff running on Mac OS X
    /// </summary>
    public static readonly bool MAC_OS_X = OS_NAME.StartsWith("Mac OS X");
    /// <summary>
    /// True iff running on FreeBSD
    /// </summary>
    public static readonly bool FREE_BSD = OS_NAME.StartsWith("FreeBSD");
    /// <summary>
    /// The value of <code>System.getProperty("os.arch")</code>.
    /// </summary>
    public static readonly string OS_ARCH = GetSysProp("os.arch", UNKNOWN);
    /// <summary>
    /// The value of <code>System.getProperty("os.version")</code>.
    /// </summary>
    public static readonly string OS_VERSION = GetSysProp("os.version", UNKNOWN);
    /// <summary>
    /// The value of <code>System.getProperty("java.vendor")</code>.
    /// </summary>
    public static readonly string JAVA_VENDOR = GetSysProp("java.vendor", UNKNOWN);
    /// <summary>
    /// True iff the Java runtime is a client runtime and C2 compiler is not enabled.
    /// </summary>
    public static readonly bool IS_CLIENT_VM = GetSysProp("java.vm.info", "").Contains("emulated-client");
    /// <summary>
    /// True iff the Java VM is based on Hotspot and has the Hotspot MX bean readable by Lucene.
    /// </summary>
    public static readonly bool IS_HOTSPOT_VM = HotspotVMOptions.IS_HOTSPOT_VM;
    /// <summary>
    /// True if jvmci is enabled (e.g. graalvm)
    /// </summary>
    public static readonly bool IS_JVMCI_VM = HotspotVMOptions["UseJVMCICompiler"].Map(bool.ValueOf()).OrElse(false);
    /// <summary>
    /// True iff running on a 64bit JVM
    /// </summary>
    public static readonly bool JRE_IS_64BIT = (ValueLayout.ADDRESS.ByteSize() == sizeof(long) );
    /// <summary>
    /// true if FMA likely means a cpu instruction and not BigDecimal logic.
    /// </summary>
    private static readonly bool HAS_FMA = (IS_CLIENT_VM == false) && HotspotVMOptions["UseFMA"].Map(bool.ValueOf()).OrElse(false);
    /// <summary>
    /// maximum supported vectorsize.
    /// </summary>
    private static readonly int MAX_VECTOR_SIZE = HotspotVMOptions["MaxVectorSize"].Map(@int.ValueOf()).OrElse(0);
    /// <summary>
    /// true for an AMD cpu with SSE4a instructions.
    /// </summary>
    private static readonly bool HAS_SSE4A = HotspotVMOptions["UseXmmI2F"].Map(bool.ValueOf()).OrElse(false);
    /// <summary>
    /// true for cpu with AVX support at least AVX2.
    /// </summary>
    private static readonly bool HAS_AVX2 = HotspotVMOptions["UseAVX"].Map(@int.ValueOf()).OrElse(0) >= 2;
    /// <summary>
    /// true for arm cpu with SVE support.
    /// </summary>
    private static readonly bool HAS_SVE = HotspotVMOptions["UseSVE"].Map(@int.ValueOf()).OrElse(0) >= 1;
    /// <summary>
    /// true iff we know VFMA has faster throughput than separate vmul/vadd.
    /// </summary>
    public static readonly bool HAS_FAST_VECTOR_FMA = HasFastVectorFMA();
    public static readonly bool NATIVE_DOT_PRODUCT_ENABLED = EnableNativeDotProduct();
    private static bool EnableNativeDotProduct()
    {
        return bool.Parse(GetSysProp("lucene.useNativeDotProduct", "false"));
    }

    public static readonly bool NATIVE_STRICT_MODE = HasNativeStrictModeOn();
    private static bool HasNativeStrictModeOn()
    {
        return bool.Parse(GetSysProp("lucene.useNativeStrict", "false"));
    }

    /// <summary>
    /// true iff we know FMA has faster throughput than separate mul/add.
    /// </summary>
    public static readonly bool HAS_FAST_SCALAR_FMA = HasFastScalarFMA();
    /// <summary>
    /// true iff we know Compress and Cast has fast throughput.
    /// </summary>
    public static readonly bool HAS_FAST_COMPRESS_MASK_CAST = HasFastCompressMaskCast();
    private static bool HasFastVectorFMA()
    {
        if (HAS_FMA)
        {
            string value = GetSysProp("lucene.useVectorFMA", "auto");
            if ("auto".Equals(value))
            {
                // newer Neoverse cores have their act together
                // the problem is just apple silicon (this is a practical heuristic)
                if (OS_ARCH.Equals("aarch64") && MAC_OS_X == false)
                {
                    return true;
                }

                // zen cores or newer, its a wash, turn it on as it doesn't hurt
                // starts to yield gains for vectors only at zen4+
                if (HAS_SSE4A && MAX_VECTOR_SIZE >= 32)
                {
                    return true;
                }

                // intel has their act together
                if (OS_ARCH.Equals("amd64") && HAS_SSE4A == false)
                {
                    return true;
                }
            }
            else
            {
                return bool.Parse(value);
            }
        }

        // everyone else is slow, until proven otherwise by benchmarks
        return false;
    }

    private static bool HasFastScalarFMA()
    {
        if (HAS_FMA)
        {
            string value = GetSysProp("lucene.useScalarFMA", "auto");
            if ("auto".Equals(value))
            {
                // newer Neoverse cores have their act together
                // the problem is just apple silicon (this is a practical heuristic)
                if (OS_ARCH.Equals("aarch64") && MAC_OS_X == false)
                {
                    return true;
                }

                // latency becomes 4 for the Zen3 (0x19h), but still a wash
                // until the Zen4 anyway, and big drop on previous zens:
                if (HAS_SSE4A && MAX_VECTOR_SIZE >= 64)
                {
                    return true;
                }

                // intel has their act together
                if (OS_ARCH.Equals("amd64") && HAS_SSE4A == false)
                {
                    return true;
                }
            }
            else
            {
                return bool.Parse(value);
            }
        }

        // everyone else is slow, until proven otherwise by benchmarks
        return false;
    }

    private static bool HasFastCompressMaskCast()
    {
        if (OS_ARCH.Equals("aarch64") && HAS_SVE)
        {
            return true;
        }

        if (OS_ARCH.Equals("amd64") && HAS_AVX2)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// The default {@link ReadAdvice} used for opening index files. It will be {@link
    /// ReadAdvice#NORMAL} by default, unless set by system property {@code
    /// org.apache.lucene.store.defaultReadAdvice}.
    /// </summary>
    public static readonly ReadAdvice DEFAULT_READADVICE = Optional.OfNullable(GetSysProp("org.apache.lucene.store.defaultReadAdvice")).Map(((a) => ReadAdvice.ValueOf(a.ToUpperCase(Locale.ROOT)))).OrElse(ReadAdvice.NORMAL);
    private static string GetSysProp(string property)
    {
        return System.GetProperty(property);
    }

    private static string GetSysProp(string property, string def)
    {
        return System.GetProperty(property, def);
    }
}