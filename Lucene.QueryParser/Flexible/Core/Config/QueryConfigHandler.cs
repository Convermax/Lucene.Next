using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Core.Util;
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

namespace Lucene.QueryParsers.Flexible.Core.Config;

/// <summary>
/// <para>
/// This class can be used to hold any query configuration and no field configuration. For field
/// configuration, it creates an empty <see cref="FieldConfig"/> object and delegate it to field config
/// listeners, these are responsible for setting up all the field configuration.
/// </para>
/// <para>
/// <see cref="QueryConfigHandler"/> should be extended by classes that intend to provide configuration
/// to <see cref="IQueryNodeProcessor"/> objects.
/// </para>
/// <para>
/// The class that extends <see cref="QueryConfigHandler"/> should also provide <see cref="FieldConfig"/>
/// objects for each collection field.
/// </para>
/// </summary>
/// <seealso cref="FieldConfig"/>
/// <seealso cref="IFieldConfigListener"/>
/// <seealso cref="QueryConfigHandler"/>
public abstract class QueryConfigHandler : AbstractQueryConfig
{
    private readonly Collection<IFieldConfigListener> listeners = new List();
    /// <summary>
    /// Returns an implementation of <see cref="FieldConfig"/> for a specific field name. If the implemented
    /// <see cref="QueryConfigHandler"/> does not know a specific field name, it may return <c>null</c>
    /// , indicating there is no configuration for that field.
    /// </summary>
    /// <param name="fieldName">the field name</param>
    /// <returns>a <see cref="FieldConfig"/> object containing the field name configuration or <c>null</c>, if the implemented <see cref="QueryConfigHandler"/> has no configuration for that field</returns>
    public virtual FieldConfig GetFieldConfig(string fieldName)
    {
        FieldConfig fieldConfig = new FieldConfig(StringUtils.ToString(fieldName));
        foreach (IFieldConfigListener listener in this.listeners)
        {
            listener.BuildFieldConfig(fieldConfig);
        }

        return fieldConfig;
    }

    /// <summary>
    /// Adds a listener. The added listeners are called in the order they are added.
    /// </summary>
    /// <param name = "listener">the listener to be added</param>
    public virtual void AddFieldConfigListener(IFieldConfigListener listener)
    {
        this.listeners.Add(listener);
    }
}
