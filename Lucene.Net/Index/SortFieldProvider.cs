using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Index;
public abstract class SortFieldProvider : NamedSPILoader.NamedSPI
{
    private class Holder
    {
        private static readonly NamedSPILoader<SortFieldProvider> LOADER = new NamedSPILoader(typeof(SortFieldProvider));
        internal static NamedSPILoader<SortFieldProvider> GetLoader()
        {
            if (LOADER == null)
            {
                throw new InvalidOperationException("You tried to lookup a SortFieldProvider by name before all SortFieldProviders could be initialized. " + "This likely happens if you call SortFieldProvider#forName from a SortFieldProviders's ctor.");
            }

            return LOADER;
        }
    }

    /// <summary>
    /// Looks up a SortFieldProvider by name
    /// </summary>
    public static SortFieldProvider ForName(string name)
    {
        return Holder.GetLoader().Lookup(name);
    }

    /// <summary>
    /// Lists all available SortFieldProviders
    /// </summary>
    public static HashSet<string> AvailableSortFieldProviders()
    {
        return Holder.GetLoader().AvailableServices();
    }

    /// <summary>
    /// Reloads the SortFieldProvider list from the given {@link ClassLoader}. Changes to the list are
    /// visible after the method ends, all iterators ({@link #availableSortFieldProviders()} ()},...)
    /// stay consistent.
    /// 
    /// <p><b>NOTE:</b> Only new SortFieldProviders are added, existing ones are never removed or
    /// replaced.
    /// 
    /// <p><em>This method is expensive and should only be called for discovery of new
    /// SortFieldProviders on the given classpath/classloader!</em>
    /// </summary>
    public static void ReloadSortFieldProviders(ClassLoader classLoader)
    {
        Holder.GetLoader().Reload(classLoader);
    }

    /// <summary>
    /// Writes a SortField to a DataOutput
    /// </summary>
    public static void Write(SortField sf, Org.Apache.Lucene.Store.DataOutput output)
    {
        Org.Apache.Lucene.Index.IndexSorter sorter = sf.GetIndexSorter();
        if (sorter == null)
        {
            throw new ArgumentException("Cannot serialize sort field " + sf);
        }

        SortFieldProvider provider = SortFieldProvider.ForName(sorter.GetProviderName());
        provider.WriteSortField(sf, output);
    }

    /// <summary>
    /// The name this SortFieldProvider is registered under
    /// </summary>
    protected readonly string name;
    /// <summary>
    /// Creates a new SortFieldProvider.
    /// 
    /// <p>The provided name will be written into the index segment: in order to for the segment to be
    /// read this class should be registered with Java's SPI mechanism (registered in META-INF/ of your
    /// jar file, etc).
    /// </summary>
    /// <param name = "name">must be all ascii alphanumeric, and less than 128 characters in length.</param>
    protected SortFieldProvider(string name)
    {
        this.name = name;
    }

    public virtual string GetName()
    {
        return name;
    }

    /// <summary>
    /// Reads a SortField from serialized bytes
    /// </summary>
    public abstract SortField ReadSortField(Org.Apache.Lucene.Store.DataInput @in);
    /// <summary>
    /// Writes a SortField to a DataOutput
    /// 
    /// <p>This is used to record index sort information in segment headers
    /// </summary>
    public abstract void WriteSortField(SortField sf, Org.Apache.Lucene.Store.DataOutput @out);
}