using System.Globalization;
using System.Reflection;

namespace Lucene.Util;

/// <summary>
/// <para>
/// Use by certain classes to match version compatibility across releases of Lucene.
/// </para>
/// <para>
/// <b>WARNING</b>: When changing the version parameter that you supply to components in Lucene,
/// do not simply change the version at search-time, but instead also adjust your indexing code to
/// match, and re-index.
/// </para>
/// </summary>
public sealed class Version
{
    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_0_0 = new Version(9, 0, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_1_0 = new Version(9, 1, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_2_0 = new Version(9, 2, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_3_0 = new Version(9, 3, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_4_0 = new Version(9, 4, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_4_1 = new Version(9, 4, 1);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_4_2 = new Version(9, 4, 2);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_5_0 = new Version(9, 5, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_6_0 = new Version(9, 6, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_7_0 = new Version(9, 7, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_8_0 = new Version(9, 8, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_9_0 = new Version(9, 9, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_9_1 = new Version(9, 9, 1);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_9_2 = new Version(9, 9, 2);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_10_0 = new Version(9, 10, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_11_0 = new Version(9, 11, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_11_1 = new Version(9, 11, 1);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_12_0 = new Version(9, 12, 0);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_12_1 = new Version(9, 12, 1);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_12_2 = new Version(9, 12, 2);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene9_12_3 = new Version(9, 12, 3);

    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Version Lucene10_0_0 = new Version(10, 0, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.1.0 release.
    /// </summary>
    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Version Lucene10_1_0 = new Version(10, 1, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.2.0 release.
    /// </summary>
    /// <remarks>
    /// <para>Deprecated: Use latest</para>
    /// <para>Deprecated: (10.3.0) Use latest</para>
    /// </remarks>
    [Obsolete("Use LATEST")]
    public static readonly Version Lucene10_2_0 = new Version(10, 2, 0);
    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Version Lucene10_2_1 = new Version(10, 2, 1);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.2.2 release.
    /// </summary>
    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Version Lucene10_2_2 = new Version(10, 2, 2);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.3.0 release.
    /// </summary>
    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Version Lucene10_3_0 = new Version(10, 3, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.3.1 release.
    /// </summary>
    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Version Lucene10_3_1 = new Version(10, 3, 1);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.3.2 release.
    /// </summary>
    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Version Lucene10_3_2 = new Version(10, 3, 2);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.4.0 release.
    /// </summary>
    /// <remarks>
    /// <para>Deprecated: Use latest</para>
    /// <para>Deprecated: (10.5.0) Use latest</para>
    /// </remarks>
    [Obsolete("Use LATEST")]
    public static readonly Version Lucene10_4_0 = new Version(10, 4, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.5.0 release.
    /// </summary>
    /// <remarks>
    /// <para>Deprecated: Use latest</para>
    /// <para>Deprecated: (10.6.0) Use latest</para>
    /// </remarks>
    [Obsolete("Use LATEST")]
    public static readonly Version Lucene10_5_0 = new Version(10, 5, 0);

    /// <summary>
    /// Match settings and bugs in Lucene's 10.5.1 release.
    /// </summary>
    /// <remarks>
    /// <para>Deprecated: Use latest</para>
    /// <para>Deprecated: (10.5.2) Use latest</para>
    /// </remarks>
    [Obsolete]
    public static readonly Version Lucene10_5_1 = new Version(10, 5, 1);

    /// <summary>
    /// Match settings and bugs in Lucene's 10.5.2 release.
    /// </summary>
    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene10_5_2 = new Version(10, 5, 2);

    /// <summary>
    /// Match settings and bugs in Lucene's 10.6.0 release.
    /// </summary>
    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete("Use LATEST")]
    public static readonly Version Lucene10_6_0 = new Version(10, 6, 0);

    /// <summary>
    /// Match settings and bugs in Lucene's 10.6.1 release.
    /// </summary>
    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene10_6_1 = new Version(10, 6, 1);

    /// <summary>
    /// Match settings and bugs in Lucene's 10.6.2 release.
    /// </summary>
    /// <remarks>Deprecated: Use latest</remarks>
    [Obsolete]
    public static readonly Version Lucene10_6_2 = new Version(10, 6, 2);

    /// <summary>
    /// <para>
    /// Match settings and bugs in Lucene's 11.0.0 release.
    /// </para>
    /// <para>
    /// Use this to get the latest &amp; greatest settings, bug fixes, etc, for Lucene.
    /// </para>
    /// </summary>
    public static readonly Version Lucene11_0_0 = new Version(11, 0, 0);
    // To add a new version:
    //  * Only add above this comment
    //  * If the new version is the newest, change LATEST below and deprecate the previous LATEST
    /// <summary>
    /// <para>
    /// <b>WARNING</b>: if you use this setting, and then upgrade to a newer release of Lucene, sizable
    /// changes may happen. If backwards compatibility is important then you should instead explicitly
    /// specify an actual version.
    /// </para>
    /// <para>
    /// If you use this constant then you may need to <b>re-index all of your documents</b> when
    /// upgrading Lucene, as the way text is indexed may have changed. Additionally, you may need to
    /// <b>re-test your entire application</b> to ensure it behaves as expected, as some defaults may
    /// have changed and may break functionality in your application.
    /// </para>
    /// </summary>
    public static readonly Version Latest = Lucene11_0_0;
    /// <summary>
    /// Constant for backwards compatibility.
    /// </summary>
    /// <remarks>Deprecated: Use <see cref="Latest"/></remarks>
    [Obsolete("Use LATEST")]
    public static readonly Version LuceneCurrent = Latest;
    /// <summary>
    /// <para>
    /// Constant for the minimal supported major version number of an index. This version is defined by
    /// the major version number that initially created the index. Segment codecs from this constant
    /// through <see cref="Latest"/> are built-in.
    /// </para>
    /// <para>
    /// This constant is manually controlled and should only be bumped when format changes make it
    /// impossible to safely read older indexes. Examples include:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Lossy encoding changes (e.g., norms format changes that cannot be recovered)</description></item>
    /// <item><description>Index-level format changes that prevent reading (e.g., segments_N file format)</description></item>
    /// <item><description>Critical corruption bugs that make older indexes potentially invalid</description></item>
    /// </list>
    /// <para>
    /// This constant should NOT be bumped automatically with major version number releases. The
    /// goal is to allow users to upgrade across multiple major version numbers when safe to do so.
    /// </para>
    /// <para>
    /// <b>When to bump this constant:</b>
    /// </para>
    /// <list type="bullet">
    /// <item><description>When introducing an incompatible on-disk format change</description></item>
    /// <item><description>When fixing a critical bug that makes older indexes potentially corrupt</description></item>
    /// <item><description>When the maintenance burden of supporting older creation versions becomes too high</description></item>
    /// </list>
    /// <para>
    /// <b>How to bump this constant:</b>
    /// </para>
    /// <list type="number">
    /// <item><description>Set the value to the last major version number before the breaking change</description></item>
    /// <item><description>Update tests to reflect the new minimum</description></item>
    /// <item><description>Update CHANGES.txt and MIGRATE.md with upgrade instructions</description></item>
    /// <item><description>Ensure IndexFormatTooOldException messages reference the new minimum</description></item>
    /// </list>
    /// <para>
    /// <b>Example:</b> If a breaking change is introduced in version 15.0.0, set this constant to
    /// 14, which will prevent indexes created with major version numbers 13 and earlier from being
    /// opened.
    /// </para>
    /// </summary>
    /// <remarks>Since: 11.0.0</remarks>
    public static readonly int MinSupportedMajor = 9;
    /// <seealso cref="PackageImplementationVersion"/>
    private static string implementationVersion;
    /// <summary>
    /// <para>
    /// Parse a version number of the form <c>"major.minor.bugfix.prerelease"</c>.
    /// </para>
    /// <para>
    /// Part <c>".bugfix"</c> and part <c>".prerelease"</c> are optional. Note that this is
    /// forwards compatible: the parsed version does not have to exist as a constant.
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static Version Parse(string version)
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
            return new Version(major, minor, bugfix, prerelease);
        }
        catch (ArgumentException iae)
        {
            ParseException pe = new ParseException("failed to parse version string \"" + version + "\": " + iae.GetMessage(), 0, iae);
            throw pe;
        }
    }

    /// <summary>
    /// <para>
    /// Parse the given version number as a constant or dot based version.
    /// </para>
    /// <para>
    /// This method allows to use <c>"LUCENE_X_Y"</c> constant names, as they are here or in Java, or version numbers in the
    /// format <c>"x.y.z"</c>.
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static Version ParseLeniently(string version)
    {
        string versionOrig = version;
        version = version.ToUpperCase(Locale.Root);
        switch (version)
        {
            case "LATEST":
            case "LUCENE_CURRENT":
            case "LUCENECURRENT":
                return Latest;
            default:
                version = version.ReplaceFirst("^LUCENE_?(\\d+)_(\\d+)_(\\d+)$", "$1.$2.$3").ReplaceFirst("^LUCENE_?(\\d+)_(\\d+)$", "$1.$2.0").ReplaceFirst("^LUCENE_(\\d)(\\d)$", "$1.$2.0");
                try
                {
                    return Parse(version);
                }
                catch (ParseException pe)
                {
                    ParseException pe2 = new ParseException("failed to parse lenient version string \"" + versionOrig + "\": " + pe.GetMessage(), 0, pe);
                    throw pe2;
                }
        }
    }

    /// <summary>
    /// Returns a new version based on raw numbers
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static Version FromBits(int major, int minor, int bugfix)
    {
        return new Version(major, minor, bugfix);
    }

    /// <summary>
    /// Major version, the difference between stable and trunk
    /// </summary>
    public readonly int Major;
    /// <summary>
    /// Minor version, incremented within the stable branch
    /// </summary>
    public readonly int Minor;
    /// <summary>
    /// Bugfix number, incremented on release branches
    /// </summary>
    public readonly int Bugfix;
    /// <summary>
    /// Prerelease version, currently 0 (alpha), 1 (beta), or 2 (final)
    /// </summary>
    public readonly int Prerelease;
    // stores the version pieces, with most significant pieces in high bits
    // ie:  | 1 byte | 1 byte | 1 byte |   2 bits   |
    //         major   minor    bugfix   prerelease
    private readonly int encodedValue;
    private Version(int major, int minor, int bugfix) : this(major, minor, bugfix, 0)
    {
    }

    private Version(int major, int minor, int bugfix, int prerelease)
    {
        this.Major = major;
        this.Minor = minor;
        this.Bugfix = bugfix;
        this.Prerelease = prerelease;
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
        if (Asserts.Enabled && !EncodedIsValid())
            throw new InvalidOperationException("EncodedIsValid()");
    }

    /// <summary>
    /// Returns true if this version is the same or after the version from the argument.
    /// </summary>
    public bool OnOrAfter(Version other)
    {
        return encodedValue >= other.encodedValue;
    }

    public override string ToString()
    {
        if (Prerelease == 0)
        {
            return "" + Major + "." + Minor + "." + Bugfix;
        }

        return "" + Major + "." + Minor + "." + Bugfix + "." + Prerelease;
    }

    public override bool Equals(object o)
    {
        return o != null && o is Version v && v.encodedValue == encodedValue;
    }

    // Used only by assert:
    private bool EncodedIsValid()
    {
        if (Asserts.Enabled && !(Major == ((encodedValue >>> 18) & 0xFF)))
            throw new InvalidOperationException("major==((encodedValue>>>18)&0xFF)");
        if (Asserts.Enabled && !(Minor == ((encodedValue >>> 10) & 0xFF)))
            throw new InvalidOperationException("minor==((encodedValue>>>10)&0xFF)");
        if (Asserts.Enabled && !(Bugfix == ((encodedValue >>> 2) & 0xFF)))
            throw new InvalidOperationException("bugfix==((encodedValue>>>2)&0xFF)");
        if (Asserts.Enabled && !(Prerelease == (encodedValue & 0x03)))
            throw new InvalidOperationException("prerelease==(encodedValue&0x03)");
        return true;
    }

    public override int GetHashCode()
    {
        return encodedValue;
    }

    /// <summary>
    /// Return Lucene's full implementation version. This version is saved in Lucene's metadata at
    /// build time (JAR manifest, module info). If it is not available, an <c>unknown</c>
    /// implementation version is returned.
    /// </summary>
    /// <returns>Lucene implementation version string, never <c>null</c>.</returns>
    public static string PackageImplementationVersion
    {
        get
        {
            // Initialize the lazy value.
            lock (typeof(Version))
            {
                if (implementationVersion == null)
                {
                    string version;
                    Assembly p = typeof(Version).Assembly;
                    version = p.GetImplementationVersion();
                    if (version == null)
                    {
                        var module = typeof(Version).GetModule();
                        if (module.IsNamed)
                        {
                            // Running as a module? Try parsing the manifest manually.
                            try
                            {
                                using (var @is = module.GetResourceAsStream("/META-INF/MANIFEST.MF"))
                                {
                                    if (@is != null)
                                    {
                                        Manifest m = new Manifest(@is);
                                        version = m.MainAttributes.GetValueOrDefault("Implementation-Version");
                                    }
                                }
                            }
                            catch (IOException e)
                            {
                                throw new IOException(nameof(IOException), e);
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
}
