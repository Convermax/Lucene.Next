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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util;
public sealed class Version
{
    /// <summary>
    /// Match settings and bugs in Lucene's 9.0.0 release.
    /// </summary>
    /// <remarks>@deprecated(9.1.0) Use latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_0_0 = new Org.Apache.Lucene.Util.Version(9, 0, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.1.0 release.
    /// </summary>
    /// <remarks>@deprecated(9.2.0) Use latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_1_0 = new Org.Apache.Lucene.Util.Version(9, 1, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.2.0 release.
    /// </summary>
    /// <remarks>@deprecated(9.3.0) Use latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_2_0 = new Org.Apache.Lucene.Util.Version(9, 2, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.3.0 release.
    /// </summary>
    /// <remarks>@deprecated(9.4.0) Use latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_3_0 = new Org.Apache.Lucene.Util.Version(9, 3, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.4.0 release.
    /// </summary>
    /// <remarks>@deprecatedUse latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_4_0 = new Org.Apache.Lucene.Util.Version(9, 4, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.4.1 release.
    /// </summary>
    /// <remarks>
    /// @deprecatedUse latest
    /// @deprecated(9.4.2) Use latest
    /// </remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_4_1 = new Org.Apache.Lucene.Util.Version(9, 4, 1);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.4.2 release.
    /// </summary>
    /// <remarks>@deprecatedUse latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_4_2 = new Org.Apache.Lucene.Util.Version(9, 4, 2);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.5.0 release.
    /// </summary>
    /// <remarks>@deprecated(9.6.0) Use latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_5_0 = new Org.Apache.Lucene.Util.Version(9, 5, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.6.0 release.
    /// </summary>
    /// <remarks>@deprecated(9.7.0) Use latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_6_0 = new Org.Apache.Lucene.Util.Version(9, 6, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.7.0 release.
    /// </summary>
    /// <remarks>@deprecated(9.8.0) Use latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_7_0 = new Org.Apache.Lucene.Util.Version(9, 7, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.8.0 release.
    /// </summary>
    /// <remarks>@deprecated(9.9.0) Use latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_8_0 = new Org.Apache.Lucene.Util.Version(9, 8, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.9.0 release.
    /// </summary>
    /// <remarks>@deprecated(9.9.1) Use latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_9_0 = new Org.Apache.Lucene.Util.Version(9, 9, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.9.1 release.
    /// </summary>
    /// <remarks>@deprecated(9.9.2) Use latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_9_1 = new Org.Apache.Lucene.Util.Version(9, 9, 1);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.9.2 release.
    /// </summary>
    /// <remarks>@deprecated(9.10.0) Use latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_9_2 = new Org.Apache.Lucene.Util.Version(9, 9, 2);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.10.0 release.
    /// </summary>
    /// <remarks>@deprecated(9.11.0) Use latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_10_0 = new Org.Apache.Lucene.Util.Version(9, 10, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.11.0 release.
    /// </summary>
    /// <remarks>
    /// @deprecatedUse latest
    /// @deprecated(9.12.0) Use latest
    /// @deprecated(9.11.1) Use latest
    /// </remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_11_0 = new Org.Apache.Lucene.Util.Version(9, 11, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.11.1 release.
    /// </summary>
    /// <remarks>@deprecatedUse latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_11_1 = new Org.Apache.Lucene.Util.Version(9, 11, 1);
    /// <summary>
    /// Match settings and bugs in Lucene's 9.12.0 release.
    /// </summary>
    /// <remarks>@deprecatedUse latest</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_9_12_0 = new Org.Apache.Lucene.Util.Version(9, 12, 0);
    /// <summary>
    /// Match settings and bugs in Lucene's 10.0.0 release.
    /// 
    /// <p>Use this to get the latest &amp; greatest settings, bug fixes, etc, for Lucene.
    /// </summary>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_10_0_0 = new Org.Apache.Lucene.Util.Version(10, 0, 0);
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
    public static readonly Org.Apache.Lucene.Util.Version LATEST = LUCENE_10_0_0;
    /// <summary>
    /// Constant for backwards compatibility.
    /// </summary>
    /// <remarks>@deprecatedUse {@link #LATEST}</remarks>
    public static readonly Org.Apache.Lucene.Util.Version LUCENE_CURRENT = LATEST;
    /// <summary>
    /// Constant for the minimal supported major version of an index. This version is defined by the
    /// version that initially created the index.
    /// </summary>
    public static readonly int MIN_SUPPORTED_MAJOR = Version.LATEST.major - 1;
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
    public static Org.Apache.Lucene.Util.Version Parse(string version)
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
            major = int.Parse(token);
        }
        catch (NumberFormatException nfe)
        {
            ParseException p = new ParseException("Failed to parse major version from \"" + token + "\" (got: " + version + ")", 0);
            p.InitCause(nfe);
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
            minor = int.Parse(token);
        }
        catch (NumberFormatException nfe)
        {
            ParseException p = new ParseException("Failed to parse minor version from \"" + token + "\" (got: " + version + ")", 0);
            p.InitCause(nfe);
            throw p;
        }

        int bugfix = 0;
        int prerelease = 0;
        if (tokens.HasMoreTokens())
        {
            token = tokens.NextToken();
            try
            {
                bugfix = int.Parse(token);
            }
            catch (NumberFormatException nfe)
            {
                ParseException p = new ParseException("Failed to parse bugfix version from \"" + token + "\" (got: " + version + ")", 0);
                p.InitCause(nfe);
                throw p;
            }

            if (tokens.HasMoreTokens())
            {
                token = tokens.NextToken();
                try
                {
                    prerelease = int.Parse(token);
                }
                catch (NumberFormatException nfe)
                {
                    ParseException p = new ParseException("Failed to parse prerelease version from \"" + token + "\" (got: " + version + ")", 0);
                    p.InitCause(nfe);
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
            return new Org.Apache.Lucene.Util.Version(major, minor, bugfix, prerelease);
        }
        catch (ArgumentException iae)
        {
            ParseException pe = new ParseException("failed to parse version string \"" + version + "\": " + iae.GetMessage(), 0);
            pe.InitCause(iae);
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
    public static Org.Apache.Lucene.Util.Version ParseLeniently(string version)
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
                    ParseException pe2 = new ParseException("failed to parse lenient version string \"" + versionOrig + "\": " + pe.GetMessage(), 0);
                    pe2.InitCause(pe);
                    throw pe2;
                }

                break;
        }
    }

    /// <summary>
    /// Returns a new version based on raw numbers
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static Org.Apache.Lucene.Util.Version FromBits(int major, int minor, int bugfix)
    {
        return new Org.Apache.Lucene.Util.Version(major, minor, bugfix);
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
    }

    /// <summary>
    /// Returns true if this version is the same or after the version from the argument.
    /// </summary>
    public bool OnOrAfter(Org.Apache.Lucene.Util.Version other)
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
        return o != null && o is Org.Apache.Lucene.Util.Version && ((Org.Apache.Lucene.Util.Version)(o)).encodedValue == encodedValue;
    }

    // Used only by assert:
    private bool EncodedIsValid()
    {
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
        lock (typeof(Org.Apache.Lucene.Util.Version))
        {
            if (implementationVersion == null)
            {
                string version;
                Package p = typeof(Org.Apache.Lucene.Util.Version).GetPackage();
                version = p.GetImplementationVersion();
                if (version == null)
                {
                    var module = typeof(Org.Apache.Lucene.Util.Version).GetModule();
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
                                    version = m.GetMainAttributes().GetValue("Implementation-Version");
                                }
                            }
                        }
                        catch (System.IO.IOException e)
                        {
                            throw new System.IO.IOException(e);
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