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
using System.Reflection;
using System.Globalization;

namespace Lucene.Util;
public sealed class Version
{
    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_0_0 = new Version(9, 0, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_1_0 = new Version(9, 1, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_2_0 = new Version(9, 2, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_3_0 = new Version(9, 3, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_4_0 = new Version(9, 4, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_4_1 = new Version(9, 4, 1);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_4_2 = new Version(9, 4, 2);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_5_0 = new Version(9, 5, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_6_0 = new Version(9, 6, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_7_0 = new Version(9, 7, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_8_0 = new Version(9, 8, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_9_0 = new Version(9, 9, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_9_1 = new Version(9, 9, 1);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_9_2 = new Version(9, 9, 2);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_10_0 = new Version(9, 10, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_11_0 = new Version(9, 11, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_11_1 = new Version(9, 11, 1);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_12_0 = new Version(9, 12, 0);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_12_1 = new Version(9, 12, 1);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_12_2 = new Version(9, 12, 2);

    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_9_12_3 = new Version(9, 12, 3);

    /// <summary>
    /// </summary>
    /// <remarks>@deprecatedUse latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Lucene.Util.Version LUCENE_10_0_0 = new Lucene.Util.Version(10, 0, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.1.0 release.
    /// </summary>
    /// <remarks>@deprecatedUse latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Lucene.Util.Version LUCENE_10_1_0 = new Lucene.Util.Version(10, 1, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.2.0 release.
    /// </summary>
    /// <remarks>
    /// @deprecatedUse latest
    /// @deprecated(10.3.0) Use latest
    /// </remarks>
    [Obsolete("Use LATEST")]
    public static readonly Lucene.Util.Version LUCENE_10_2_0 = new Lucene.Util.Version(10, 2, 0);
    /// <summary>
    /// </summary>
    /// <remarks>@deprecatedUse latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Lucene.Util.Version LUCENE_10_2_1 = new Lucene.Util.Version(10, 2, 1);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.2.2 release.
    /// </summary>
    /// <remarks>@deprecatedUse latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Lucene.Util.Version LUCENE_10_2_2 = new Lucene.Util.Version(10, 2, 2);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.3.0 release.
    /// </summary>
    /// <remarks>@deprecatedUse latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Lucene.Util.Version LUCENE_10_3_0 = new Lucene.Util.Version(10, 3, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.3.1 release.
    /// </summary>
    /// <remarks>@deprecatedUse latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Lucene.Util.Version LUCENE_10_3_1 = new Lucene.Util.Version(10, 3, 1);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.3.2 release.
    /// </summary>
    /// <remarks>@deprecatedUse latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Lucene.Util.Version LUCENE_10_3_2 = new Lucene.Util.Version(10, 3, 2);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.4.0 release.
    /// </summary>
    /// <remarks>
    /// @deprecatedUse latest
    /// @deprecated(10.5.0) Use latest
    /// </remarks>
    [Obsolete("Use LATEST")]
    public static readonly Lucene.Util.Version LUCENE_10_4_0 = new Lucene.Util.Version(10, 4, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.5.0 release.
    /// </summary>
    /// <remarks>
    /// @deprecatedUse latest
    /// @deprecated(10.6.0) Use latest
    /// </remarks>
    [Obsolete("Use LATEST")]
    public static readonly Lucene.Util.Version LUCENE_10_5_0 = new Lucene.Util.Version(10, 5, 0);

    /// <summary>
    /// Match settings and bugs in Lucene's 10.5.1 release.
    /// </summary>
    /// <remarks>@deprecated Use latest</remarks>
    /// <remarks>@deprecated (10.5.2) Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_10_5_1 = new Version(10, 5, 1);

    /// <summary>
    /// Match settings and bugs in Lucene's 10.5.2 release.
    /// </summary>
    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_10_5_2 = new Version(10, 5, 2);

    /// <summary>
    /// Match settings and bugs in Lucene's 10.6.0 release.
    /// </summary>
    /// <remarks>@deprecatedUse latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Lucene.Util.Version LUCENE_10_6_0 = new Lucene.Util.Version(10, 6, 0);

    /// <summary>
    /// Match settings and bugs in Lucene's 10.6.1 release.
    /// </summary>
    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_10_6_1 = new Version(10, 6, 1);

    /// <summary>
    /// Match settings and bugs in Lucene's 10.6.2 release.
    /// </summary>
    /// <remarks>@deprecated Use latest</remarks>
    [Obsolete]
    public static readonly Version LUCENE_10_6_2 = new Version(10, 6, 2);

    /// <summary>
    /// Match settings and bugs in Lucene's 11.0.0 release.
    /// 
    /// <p>Use this to get the latest &amp; greatest settings, bug fixes, etc, for Lucene.
    /// </summary>
    public static readonly Lucene.Util.Version LUCENE_11_0_0 = new Lucene.Util.Version(11, 0, 0);
    // To add a new version:
    //  * Only add above this comment
    //  * If the new version is the newest, change LATEST below and deprecate the previous LATEST
    /// <summary>
    /// <b>WARNING</b>: if you use this setting, and then upgrade to a newer release of Lucene, sizable
    /// changes may happen. If backwards compatibility is important then you should instead explicitly
    /// specify an actual version.
    /// 
    /// <p>If you use this constant then you may need to <b>re-index all of your documents</b> when
    /// upgrading Lucene, as the way text is indexed may have changed. Additionally, you may need to
    /// <b>re-test your entire application</b> to ensure it behaves as expected, as some defaults may
    /// have changed and may break functionality in your application.
    /// </summary>
    public static readonly Lucene.Util.Version LATEST = LUCENE_11_0_0;
    /// <summary>
    /// Constant for backwards compatibility.
    /// </summary>
    /// <remarks>@deprecatedUse {@link #LATEST}</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Lucene.Util.Version LUCENE_CURRENT = LATEST;
    /// <summary>
    /// Constant for the minimal supported major version number of an index. This version is defined by
    /// the major version number that initially created the index. Segment codecs from this constant
    /// through {@link #LATEST} are built-in.
    /// 
    /// <p>This constant is manually controlled and should only be bumped when format changes make it
    /// impossible to safely read older indexes. Examples include:
    /// 
    /// <ul>
    ///   <li>Lossy encoding changes (e.g., norms format changes that cannot be recovered)
    ///   <li>Index-level format changes that prevent reading (e.g., segments_N file format)
    ///   <li>Critical corruption bugs that make older indexes potentially invalid
    /// </ul>
    /// 
    /// <p>This constant should NOT be bumped automatically with major version number releases. The
    /// goal is to allow users to upgrade across multiple major version numbers when safe to do so.
    /// 
    /// <p><b>When to bump this constant:</b>
    /// 
    /// <ul>
    ///   <li>When introducing an incompatible on-disk format change
    ///   <li>When fixing a critical bug that makes older indexes potentially corrupt
    ///   <li>When the maintenance burden of supporting older creation versions becomes too high
    /// </ul>
    /// 
    /// <p><b>How to bump this constant:</b>
    /// 
    /// <ol>
    ///   <li>Set the value to the last major version number before the breaking change
    ///   <li>Update tests to reflect the new minimum
    ///   <li>Update CHANGES.txt and MIGRATE.md with upgrade instructions
    ///   <li>Ensure IndexFormatTooOldException messages reference the new minimum
    /// </ol>
    /// 
    /// <p><b>Example:</b> If a breaking change is introduced in version 15.0.0, set this constant to
    /// 14, which will prevent indexes created with major version numbers 13 and earlier from being
    /// opened.
    /// </summary>
    /// <remarks>@since11.0.0</remarks>
    public static readonly int MIN_SUPPORTED_MAJOR = 9;
    /// <summary>
    /// </summary>
    /// <remarks>@see#getPackageImplementationVersion()</remarks>
    private static string implementationVersion;
    /// <summary>
    /// Parse a version number of the form {@code "major.minor.bugfix.prerelease"}.
    /// 
    /// <p>Part {@code ".bugfix"} and part {@code ".prerelease"} are optional. Note that this is
    /// forwards compatible: the parsed version does not have to exist as a constant.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static Lucene.Util.Version Parse(string version)
    {
        StrictStringTokenizer tokens = new StrictStringTokenizer(version, '.');
        if (tokens.HasMoreTokens() == false)
        {
            throw new ParseException("Version is not in form major.minor.bugfix(.prerelease) (got: " + version + ")", 0);
        }

        int major;
        string token = tokens.NextToken();
        try
        {
            major = int.Parse(token, CultureInfo.InvariantCulture);
        }
        catch (Exception nfe) when (nfe is FormatException or OverflowException)
        {
            ParseException p = new ParseException("Failed to parse major version from \"" + token + "\" (got: " + version + ")", 0, nfe);
            throw p;
        }

        if (tokens.HasMoreTokens() == false)
        {
            throw new ParseException("Version is not in form major.minor.bugfix(.prerelease) (got: " + version + ")", 0);
        }

        int minor;
        token = tokens.NextToken();
        try
        {
            minor = int.Parse(token, CultureInfo.InvariantCulture);
        }
        catch (Exception nfe) when (nfe is FormatException or OverflowException)
        {
            ParseException p = new ParseException("Failed to parse minor version from \"" + token + "\" (got: " + version + ")", 0, nfe);
            throw p;
        }

        int bugfix = 0;
        int prerelease = 0;
        if (tokens.HasMoreTokens())
        {
            token = tokens.NextToken();
            try
            {
                bugfix = int.Parse(token, CultureInfo.InvariantCulture);
            }
            catch (Exception nfe) when (nfe is FormatException or OverflowException)
            {
                ParseException p = new ParseException("Failed to parse bugfix version from \"" + token + "\" (got: " + version + ")", 0, nfe);
                throw p;
            }

            if (tokens.HasMoreTokens())
            {
                token = tokens.NextToken();
                try
                {
                    prerelease = int.Parse(token, CultureInfo.InvariantCulture);
                }
                catch (Exception nfe) when (nfe is FormatException or OverflowException)
                {
                    ParseException p = new ParseException("Failed to parse prerelease version from \"" + token + "\" (got: " + version + ")", 0, nfe);
                    throw p;
                }

                if (prerelease == 0)
                {
                    throw new ParseException("Invalid value " + prerelease + " for prerelease; should be 1 or 2 (got: " + version + ")", 0);
                }

                if (tokens.HasMoreTokens())
                {
                    // Too many tokens!
                    throw new ParseException("Version is not in form major.minor.bugfix(.prerelease) (got: " + version + ")", 0);
                }
            }
        }

        try
        {
            return new Lucene.Util.Version(major, minor, bugfix, prerelease);
        }
        catch (ArgumentException iae)
        {
            ParseException pe = new ParseException("failed to parse version string \"" + version + "\": " + iae.GetMessage(), 0, iae);
            throw pe;
        }
    }

    /// <summary>
    /// Parse the given version number as a constant or dot based version.
    /// 
    /// <p>This method allows to use {@code "LUCENE_X_Y"} constant names, or version numbers in the
    /// format {@code "x.y.z"}.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static Lucene.Util.Version ParseLeniently(string version)
    {
        string versionOrig = version;
        version = version.ToUpperCase(Locale.ROOT);
        switch (version)
        {
            case "LATEST":
            case "LUCENE_CURRENT":
                return LATEST;
            default:
                version = version.ReplaceFirst("^LUCENE_(\\d+)_(\\d+)_(\\d+)$", "$1.$2.$3").ReplaceFirst("^LUCENE_(\\d+)_(\\d+)$", "$1.$2.0").ReplaceFirst("^LUCENE_(\\d)(\\d)$", "$1.$2.0");
                try
                {
                    return Parse(version);
                }
                catch (ParseException pe)
                {
                    ParseException pe2 = new ParseException("failed to parse lenient version string \"" + versionOrig + "\": " + pe.GetMessage(), 0, pe);
                    throw pe2;
                }

                break;
        }
    }

    /// <summary>
    /// Returns a new version based on raw numbers
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static Lucene.Util.Version FromBits(int major, int minor, int bugfix)
    {
        return new Lucene.Util.Version(major, minor, bugfix);
    }

    /// <summary>
    /// Major version, the difference between stable and trunk
    /// </summary>
    public readonly int major;
    /// <summary>
    /// Minor version, incremented within the stable branch
    /// </summary>
    public readonly int minor;
    /// <summary>
    /// Bugfix number, incremented on release branches
    /// </summary>
    public readonly int bugfix;
    /// <summary>
    /// Prerelease version, currently 0 (alpha), 1 (beta), or 2 (final)
    /// </summary>
    public readonly int prerelease;
    // stores the version pieces, with most significant pieces in high bits
    // ie:  | 1 byte | 1 byte | 1 byte |   2 bits   |
    //         major   minor    bugfix   prerelease
    private readonly int encodedValue;
    private Version(int major, int minor, int bugfix) : this(major, minor, bugfix, 0)
    {
    }

    private Version(int major, int minor, int bugfix, int prerelease)
    {
        this.major = major;
        this.minor = minor;
        this.bugfix = bugfix;
        this.prerelease = prerelease;
        // NOTE: do not enforce major version so we remain future proof, except to
        // make sure it fits in the 8 bits we encode it into:
        if (major > 255 || major < 0)
        {
            throw new ArgumentException("Illegal major version: " + major);
        }

        if (minor > 255 || minor < 0)
        {
            throw new ArgumentException("Illegal minor version: " + minor);
        }

        if (bugfix > 255 || bugfix < 0)
        {
            throw new ArgumentException("Illegal bugfix version: " + bugfix);
        }

        if (prerelease > 2 || prerelease < 0)
        {
            throw new ArgumentException("Illegal prerelease version: " + prerelease);
        }

        if (prerelease != 0 && (minor != 0 || bugfix != 0))
        {
            throw new ArgumentException("Prerelease version only supported with major release (got prerelease: " + prerelease + ", minor: " + minor + ", bugfix: " + bugfix + ")");
        }

        encodedValue = major << 18 | minor << 10 | bugfix << 2 | prerelease;
        if (Asserts.Enabled && !(EncodedIsValid()))
            throw new InvalidOperationException("EncodedIsValid()");
    }

    /// <summary>
    /// Returns true if this version is the same or after the version from the argument.
    /// </summary>
    public bool OnOrAfter(Lucene.Util.Version other)
    {
        return encodedValue >= other.encodedValue;
    }

    public override string ToString()
    {
        if (prerelease == 0)
        {
            return "" + major + "." + minor + "." + bugfix;
        }

        return "" + major + "." + minor + "." + bugfix + "." + prerelease;
    }

    public override bool Equals(object o)
    {
        return o != null && o is Lucene.Util.Version v && v.encodedValue == encodedValue;
    }

    // Used only by assert:
    private bool EncodedIsValid()
    {
        if (Asserts.Enabled && !(major == ((encodedValue >>> 18) & 0xFF)))
            throw new InvalidOperationException("major==((encodedValue>>>18)&0xFF)");
        if (Asserts.Enabled && !(minor == ((encodedValue >>> 10) & 0xFF)))
            throw new InvalidOperationException("minor==((encodedValue>>>10)&0xFF)");
        if (Asserts.Enabled && !(bugfix == ((encodedValue >>> 2) & 0xFF)))
            throw new InvalidOperationException("bugfix==((encodedValue>>>2)&0xFF)");
        if (Asserts.Enabled && !(prerelease == (encodedValue & 0x03)))
            throw new InvalidOperationException("prerelease==(encodedValue&0x03)");
        return true;
    }

    public override int GetHashCode()
    {
        return encodedValue;
    }

    /// <summary>
    /// Return Lucene's full implementation version. This version is saved in Lucene's metadata at
    /// build time (JAR manifest, module info). If it is not available, an {@code unknown}
    /// implementation version is returned.
    /// </summary>
    /// <returns>Lucene implementation version string, never {@code null}.</returns>
    public static string GetPackageImplementationVersion()
    {
        // Initialize the lazy value.
        lock (typeof(Lucene.Util.Version))
        {
            if (implementationVersion == null)
            {
                string version;
                Assembly p = typeof(Lucene.Util.Version).Assembly;
                version = p.GetImplementationVersion();
                if (version == null)
                {
                    var module = typeof(Lucene.Util.Version).GetModule();
                    if (module.IsNamed())
                    {
                        // Running as a module? Try parsing the manifest manually.
                        try
                        {
                            using (var @is = module.GetResourceAsStream("/META-INF/MANIFEST.MF"))
                            {
                                if (@is != null)
                                {
                                    Manifest m = new Manifest(@is);
                                    version = m.GetMainAttributes().GetValueOrDefault("Implementation-Version");
                                }
                            }
                        }
                        catch (System.IO.IOException e)
                        {
                            throw new System.IO.IOException(nameof(IOException), e);
                        }
                    }
                }

                if (version == null)
                {
                    version = "unknown";
                }

                implementationVersion = version;
            }

            return implementationVersion;
        }
    }
}