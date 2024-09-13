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
public abstract class DocValuesFormat : NamedSPILoader<DocValuesFormat>.NamedSPI
{
    /// <summary>
    /// This static holder class prevents classloading deadlock by delaying init of doc values formats
    /// until needed.
    /// </summary>
    private sealed class Holder
    {
        private static readonly NamedSPILoader<DocValuesFormat> LOADER = new NamedSPILoader<DocValuesFormat>(typeof(DocValuesFormat));
        private Holder()
        {
        }

        internal static NamedSPILoader<DocValuesFormat> GetLoader()
        {
            if (LOADER == null)
            {
                throw new InvalidOperationException("You tried to lookup a DocValuesFormat by name before all formats could be initialized. " + "This likely happens if you call DocValuesFormat#forName from a DocValuesFormat's ctor.");
            }

            return LOADER;
        }
    }

    /// <summary>
    /// Unique name that's used to retrieve this format when reading the index.
    /// </summary>
    private readonly string name;
    /// <summary>
    /// Creates a new docvalues format.
    /// 
    /// <p>The provided name will be written into the index segment in some configurations (such as
    /// when using {@code PerFieldDocValuesFormat}): in such configurations, for the segment to be read
    /// this class should be registered with Java's SPI mechanism (registered in META-INF/ of your jar
    /// file, etc).
    /// </summary>
    /// <param name = "name">must be all ascii alphanumeric, and less than 128 characters in length.</param>
    protected DocValuesFormat(string name)
    {
        NamedSPILoader<DocValuesFormat>.CheckServiceName(name);
        this.name = name;
    }

    /// <summary>
    /// Returns a {@link DocValuesConsumer} to write docvalues to the index.
    /// </summary>
    public abstract DocValuesConsumer FieldsConsumer(SegmentWriteState state);
    /// <summary>
    /// Returns a {@link DocValuesProducer} to read docvalues from the index.
    /// 
    /// <p>NOTE: by the time this call returns, it must hold open any files it will need to use; else,
    /// those files may be deleted. Additionally, required files may be deleted during the execution of
    /// this call before there is a chance to open them. Under these circumstances an IOException
    /// should be thrown by the implementation. IOExceptions are expected and will automatically cause
    /// a retry of the segment opening logic with the newly revised segments.
    /// </summary>
    public abstract DocValuesProducer FieldsProducer(SegmentReadState state);
    public string GetName()
    {
        return name;
    }

    public virtual string ToString()
    {
        return "DocValuesFormat(name=" + name + ")";
    }

    /// <summary>
    /// looks up a format by name
    /// </summary>
    public static DocValuesFormat ForName(string name)
    {
        return Holder.GetLoader().Lookup(name);
    }

    /// <summary>
    /// returns a list of all available format names
    /// </summary>
    public static HashSet<string> AvailableDocValuesFormats()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// Reloads the DocValues format list from the given {@link ClassLoader}. Changes to the docvalues
    /// formats are visible after the method ends, all iterators ({@link
    /// #availableDocValuesFormats()},...) stay consistent.
    /// 
    /// <p><b>NOTE:</b> Only new docvalues formats are added, existing ones are never removed or
    /// replaced.
    /// 
    /// <p><em>This method is expensive and should only be called for discovery of new docvalues
    /// formats on the given classpath/classloader!</em>
    /// </summary>
    public static void ReloadDocValuesFormats(ClassLoader classloader)
    {
        Holder.GetLoader().Reload(classloader);
    }
}