using System.Runtime.InteropServices;
using Lucene.Store;

namespace Lucene.Util;

/// <summary>
/// Some useful constants.
/// </summary>
public sealed class Constants
{
    // can't construct
    private Constants()
    {
    }

    private static readonly string Unknown = "Unknown";
    /// <summary>
    /// JVM vendor info.
    /// </summary>
    public static readonly string JvmVendor = GetSysProp("java.vm.vendor", Unknown);
    /// <summary>
    /// JVM vendor name.
    /// </summary>
    public static readonly string JvmName = GetSysProp("java.vm.name", Unknown);
    /// <summary>
    /// The name of the system as Java's <c>System.getProperty("os.name")</c> has it, without the version of Windows.
    /// </summary>
    public static readonly string OsName = OperatingSystem.IsLinux() ? "Linux" : OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsMacOS() ? "Mac OS X" : RuntimeInformation.OSDescription;
    /// <summary>
    /// True iff running on Linux.
    /// </summary>
    public static readonly bool Linux = OperatingSystem.IsLinux();
    /// <summary>
    /// True iff running on Windows.
    /// </summary>
    public static readonly bool Windows = OperatingSystem.IsWindows();
    /// <summary>
    /// True iff running on SunOS.
    /// </summary>
    public static readonly bool SunOs = OsName.Contains("SunOS");
    /// <summary>
    /// True iff running on Mac OS X
    /// </summary>
    public static readonly bool MacOsX = OperatingSystem.IsMacOS();
    /// <summary>
    /// True iff running on FreeBSD
    /// </summary>
    public static readonly bool FreeBsd = OperatingSystem.IsFreeBSD();
    /// <summary>
    /// The kind of processor as Java's <c>System.getProperty("os.arch")</c> has it.
    /// </summary>
    public static readonly string OsArch = RuntimeInformation.ProcessArchitecture switch { Architecture.X64 => "amd64", Architecture.Arm64 => "aarch64", Architecture a => a.ToString().ToLowerInvariant() };
    /// <summary>
    /// The version of the system.
    /// </summary>
    public static readonly string OsVersion = Environment.OSVersion.Version.ToString();
    /// <summary>
    /// What stands for Java here, <c>.NET 11.0.1</c> for example.
    /// </summary>
    public static readonly string JavaVendor = RuntimeInformation.FrameworkDescription;
    /// <summary>
    /// True iff the Java runtime is a client runtime and C2 compiler is not enabled.
    /// </summary>
    public static readonly bool IsClientVm = GetSysProp("java.vm.info", "").Contains("emulated-client");
    /// <summary>
    /// True iff the Java VM is based on Hotspot and has the Hotspot MX bean readable by Lucene.
    /// </summary>
    public static readonly bool IsHotspotVm = HotspotVMOptions.IsHotspotVm;
    /// <summary>
    /// True iff running on a 64bit JVM
    /// </summary>
    public static readonly bool JreIs64bit = Environment.Is64BitProcess;
    /// <summary>
    /// true if FMA likely means a cpu instruction and not BigDecimal logic.
    /// </summary>
    private static readonly bool HasFma = (IsClientVm == false) && HotspotVMOptions.Get("UseFMA").Map(bool.Parse).OrElse(false);
    /// <summary>
    /// maximum supported vectorsize.
    /// </summary>
    private static readonly int MaxVectorSize = HotspotVMOptions.Get("MaxVectorSize").Map(int.Parse).OrElse(0);
    /// <summary>
    /// true for an AMD cpu with SSE4a instructions.
    /// </summary>
    private static readonly bool HasSse4a = HotspotVMOptions.Get("UseXmmI2F").Map(bool.Parse).OrElse(false);
    /// <summary>
    /// true for cpu with AVX-512 support.
    /// </summary>
    public static readonly bool HasAvx512 = HotspotVMOptions.Get("UseAVX").Map(int.Parse).OrElse(0) >= 3;

    /// <summary>
    /// true for cpu with AVX support at least AVX2.
    /// </summary>
    public static readonly bool HasAvx2 = HotspotVMOptions.Get("UseAVX").Map(int.Parse).OrElse(0) >= 2;
    /// <summary>
    /// true for arm cpu with SVE support.
    /// </summary>
    public static readonly bool HasSve = HotspotVMOptions.Get("UseSVE").Map(int.Parse).OrElse(0) >= 1;
    /// <summary>
    /// true iff we know VFMA has faster throughput than separate vmul/vadd.
    /// </summary>
    public static readonly bool HasFastVectorFma = HasFastVectorFMA();
    public static readonly bool NativeDotProductEnabled = EnableNativeDotProduct();
    private static bool EnableNativeDotProduct()
    {
        return bool.Parse(GetSysProp("lucene.useNativeDotProduct", "false"));
    }

    public static readonly bool NativeStrictMode = HasNativeStrictModeOn();
    private static bool HasNativeStrictModeOn()
    {
        return bool.Parse(GetSysProp("lucene.useNativeStrict", "false"));
    }

    /// <summary>
    /// true iff we know FMA has faster throughput than separate mul/add.
    /// </summary>
    public static readonly bool HasFastScalarFma = HasFastScalarFMA();
    /// <summary>
    /// true iff we know Compress and Cast has fast throughput.
    /// </summary>
    public static readonly bool HasFastCompressMaskCast = DetectFastCompressMaskCast();
    private static bool HasFastVectorFMA()
    {
        if (HasFma)
        {
            string value = GetSysProp("lucene.useVectorFMA", "auto");
            if ("auto".Equals(value))
            {
                // newer Neoverse cores have their act together
                // the problem is just apple silicon (this is a practical heuristic)
                if (OsArch.Equals("aarch64") && MacOsX == false)
                {
                    return true;
                }

                // zen cores or newer, its a wash, turn it on as it doesn't hurt
                // starts to yield gains for vectors only at zen4+
                if (HasSse4a && MaxVectorSize >= 32)
                {
                    return true;
                }

                // intel has their act together
                if (OsArch.Equals("amd64") && HasSse4a == false)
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
        if (HasFma)
        {
            string value = GetSysProp("lucene.useScalarFMA", "auto");
            if ("auto".Equals(value))
            {
                // newer Neoverse cores have their act together
                // the problem is just apple silicon (this is a practical heuristic)
                if (OsArch.Equals("aarch64") && MacOsX == false)
                {
                    return true;
                }

                // latency becomes 4 for the Zen3 (0x19h), but still a wash
                // until the Zen4 anyway, and big drop on previous zens:
                if (HasSse4a && MaxVectorSize >= 64)
                {
                    return true;
                }

                // intel has their act together
                if (OsArch.Equals("amd64") && HasSse4a == false)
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

    private static bool DetectFastCompressMaskCast()
    {
        if (OsArch.Equals("aarch64") && HasSve)
        {
            return true;
        }

        if (OsArch.Equals("amd64") && HasAvx2)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// The default <see cref="ReadAdvice"/> used for opening index files. It will be <c>ReadAdvice.NORMAL</c> by default, unless set by system property <c>Lucene.store.defaultReadAdvice</c>.
    /// </summary>
    public static readonly ReadAdvice DefaultReadadvice = Optional<ReadAdvice>.OfNullable(GetSysProp("Lucene.store.defaultReadAdvice")).Map((a) => EnumUtils.ValueOf<ReadAdvice>(a.ToUpperCase(Locale.Root))).OrElse(ReadAdvice.Normal);
    private static string GetSysProp(string property)
    {
        return JavaSystem.GetProperty(property);
    }

    private static string GetSysProp(string property, string def)
    {
        return JavaSystem.GetProperty(property, def);
    }
}
