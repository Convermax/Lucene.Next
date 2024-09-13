using Lucene.Codecs.Perfield;
using Lucene.Index;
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

namespace Lucene.Codecs;
public abstract class PostingsFormat : NamedSPILoader<PostingsFormat>.NamedSPI
{
    /// <summary>
    /// This static holder class prevents classloading deadlock by delaying init of postings formats
    /// until needed.
    /// </summary>
    private sealed class Holder
    {
        private static readonly NamedSPILoader<PostingsFormat> LOADER = new NamedSPILoader<PostingsFormat>(typeof(PostingsFormat));
        private Holder()
        {
        }

        internal static NamedSPILoader<PostingsFormat> GetLoader()
        {
            if (LOADER == null)
            {
                throw new InvalidOperationException("You tried to lookup a PostingsFormat by name before all formats could be initialized. " + "This likely happens if you call PostingsFormat#forName from a PostingsFormat's ctor.");
            }

            return LOADER;
        }
    }

    /// <summary>
    /// Zero-length {@code PostingsFormat} array.
    /// </summary>
    public static readonly PostingsFormat[] EMPTY = new PostingsFormat[0];
    /// <summary>
    /// Unique name that's used to retrieve this format when reading the index.
    /// </summary>
    private readonly string name;
    /// <summary>
    /// Creates a new postings format.
    /// 
    /// <p>The provided name will be written into the index segment in some configurations (such as
    /// when using {@link PerFieldPostingsFormat}): in such configurations, for the segment to be read
    /// this class should be registered with Java's SPI mechanism (registered in META-INF/ of your jar
    /// file, etc).
    /// </summary>
    /// <param name = "name">must be all ascii alphanumeric, and less than 128 characters in length.</param>
    protected PostingsFormat(string name)
    {
        // TODO: can we somehow detect name conflicts here?  Two different classes trying to claim the
        // same name?  Otherwise you see confusing errors...
        NamedSPILoader<PostingsFormat>.CheckServiceName(name);
        this.name = name;
    }

    /// <summary>
    /// Returns this posting format's name
    /// </summary>
    public string GetName()
    {
        return name;
    }

    /// <summary>
    /// Writes a new segment
    /// </summary>
    public abstract FieldsConsumer FieldsConsumer(SegmentWriteState state);
    /// <summary>
    /// Reads a segment. NOTE: by the time this call returns, it must hold open any files it will need
    /// to use; else, those files may be deleted. Additionally, required files may be deleted during
    /// the execution of this call before there is a chance to open them. Under these circumstances an
    /// IOException should be thrown by the implementation. IOExceptions are expected and will
    /// automatically cause a retry of the segment opening logic with the newly revised segments.
    /// </summary>
    public abstract FieldsProducer FieldsProducer(SegmentReadState state);
    public virtual string ToString()
    {
        return "PostingsFormat(name=" + name + ")";
    }

    /// <summary>
    /// looks up a format by name
    /// </summary>
    public static PostingsFormat ForName(string name)
    {
        return Holder.GetLoader().Lookup(name);
    }

    /// <summary>
    /// returns a list of all available format names
    /// </summary>
    public static HashSet<string> AvailablePostingsFormats()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// Reloads the postings format list from the given {@link ClassLoader}. Changes to the postings
    /// formats are visible after the method ends, all iterators ({@link
    /// #availablePostingsFormats()},...) stay consistent.
    /// 
    /// <p><b>NOTE:</b> Only new postings formats are added, existing ones are never removed or
    /// replaced.
    /// 
    /// <p><em>This method is expensive and should only be called for discovery of new postings formats
    /// on the given classpath/classloader!</em>
    /// </summary>
    public static void ReloadPostingsFormats(ClassLoader classloader)
    {
        Holder.GetLoader().Reload(classloader);
    }
}