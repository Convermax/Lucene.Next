using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Codecs;
public abstract class Codec : NamedSPILoader.NamedSPI
{
    /// <summary>
    /// This static holder class prevents classloading deadlock by delaying init of default codecs and
    /// available codecs until needed.
    /// </summary>
    private sealed class Holder
    {
        private static readonly NamedSPILoader<Codec> LOADER = new NamedSPILoader(typeof(Codec));
        private Holder()
        {
        }

        internal static NamedSPILoader<Codec> GetLoader()
        {
            if (LOADER == null)
            {
                throw new InvalidOperationException("You tried to lookup a Codec by name before all Codecs could be initialized. " + "This likely happens if you call Codec#forName from a Codec's ctor.");
            }

            return LOADER;
        }

        internal static Codec defaultCodec = LOADER.Lookup("Lucene100");
    }

    private readonly string name;
    /// <summary>
    /// Creates a new codec.
    /// 
    /// <p>The provided name will be written into the index segment: in order to for the segment to be
    /// read this class should be registered with Java's SPI mechanism (registered in META-INF/ of your
    /// jar file, etc).
    /// </summary>
    /// <param name = "name">must be all ascii alphanumeric, and less than 128 characters in length.</param>
    protected Codec(string name)
    {
        NamedSPILoader.CheckServiceName(name);
        this.name = name;
    }

    /// <summary>
    /// Returns this codec's name
    /// </summary>
    public string GetName()
    {
        return name;
    }

    /// <summary>
    /// Encodes/decodes postings
    /// </summary>
    public abstract PostingsFormat PostingsFormat();
    /// <summary>
    /// Encodes/decodes docvalues
    /// </summary>
    public abstract DocValuesFormat DocValuesFormat();
    /// <summary>
    /// Encodes/decodes stored fields
    /// </summary>
    public abstract StoredFieldsFormat StoredFieldsFormat();
    /// <summary>
    /// Encodes/decodes term vectors
    /// </summary>
    public abstract TermVectorsFormat TermVectorsFormat();
    /// <summary>
    /// Encodes/decodes field infos file
    /// </summary>
    public abstract FieldInfosFormat FieldInfosFormat();
    /// <summary>
    /// Encodes/decodes segment info file
    /// </summary>
    public abstract SegmentInfoFormat SegmentInfoFormat();
    /// <summary>
    /// Encodes/decodes document normalization values
    /// </summary>
    public abstract NormsFormat NormsFormat();
    /// <summary>
    /// Encodes/decodes live docs
    /// </summary>
    public abstract LiveDocsFormat LiveDocsFormat();
    /// <summary>
    /// Encodes/decodes compound files
    /// </summary>
    public abstract CompoundFormat CompoundFormat();
    /// <summary>
    /// Encodes/decodes points index
    /// </summary>
    public abstract PointsFormat PointsFormat();
    /// <summary>
    /// Encodes/decodes numeric vector fields
    /// </summary>
    public abstract KnnVectorsFormat KnnVectorsFormat();
    /// <summary>
    /// looks up a codec by name
    /// </summary>
    public static Codec ForName(string name)
    {
        return Holder.GetLoader().Lookup(name);
    }

    /// <summary>
    /// returns a list of all available codec names
    /// </summary>
    public static HashSet<string> AvailableCodecs()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// Reloads the codec list from the given {@link ClassLoader}. Changes to the codecs are visible
    /// after the method ends, all iterators ({@link #availableCodecs()},...) stay consistent.
    /// 
    /// <p><b>NOTE:</b> Only new codecs are added, existing ones are never removed or replaced.
    /// 
    /// <p><em>This method is expensive and should only be called for discovery of new codecs on the
    /// given classpath/classloader!</em>
    /// </summary>
    public static void ReloadCodecs(ClassLoader classloader)
    {
        Holder.GetLoader().Reload(classloader);
    }

    /// <summary>
    /// expert: returns the default codec used for newly created {@link IndexWriterConfig}s.
    /// </summary>
    public static Codec GetDefault()
    {
        if (Holder.defaultCodec == null)
        {
            throw new InvalidOperationException("You tried to lookup the default Codec before all Codecs could be initialized. " + "This likely happens if you try to get it from a Codec's ctor.");
        }

        return Holder.defaultCodec;
    }

    /// <summary>
    /// expert: sets the default codec used for newly created {@link IndexWriterConfig}s.
    /// </summary>
    public static void SetDefault(Codec codec)
    {
        Holder.defaultCodec = Objects.RequireNonNull(codec);
    }

    /// <summary>
    /// returns the codec's name. Subclasses can override to provide more detail (such as parameters).
    /// </summary>
    public virtual string ToString()
    {
        return name;
    }
}