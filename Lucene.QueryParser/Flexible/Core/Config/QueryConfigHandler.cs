using Lucene.Queryparser.Flexible.Core.Processors;
using Lucene.Queryparser.Flexible.Core.Util;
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

namespace Lucene.Queryparser.Flexible.Core.Config;
public abstract class QueryConfigHandler : AbstractQueryConfig
{
    private readonly LinkedList<FieldConfigListener> listeners = new LinkedList();
    /// <summary>
    /// Returns an implementation of {@link FieldConfig} for a specific field name. If the implemented
    /// {@link QueryConfigHandler} does not know a specific field name, it may return <code>null</code>
    /// , indicating there is no configuration for that field.
    /// </summary>
    /// <param name = "fieldName">the field name</param>
    /// <returns>a {@link FieldConfig} object containing the field name configuration or <code>null
    ///     </code>, if the implemented {@link QueryConfigHandler} has no configuration for that field</returns>
    public virtual FieldConfig GetFieldConfig(string fieldName)
    {
        FieldConfig fieldConfig = new FieldConfig(StringUtils.ToString(fieldName));
        foreach (FieldConfigListener listener in this.listeners)
        {
            listener.BuildFieldConfig(fieldConfig);
        }

        return fieldConfig;
    }

    /// <summary>
    /// Adds a listener. The added listeners are called in the order they are added.
    /// </summary>
    /// <param name = "listener">the listener to be added</param>
    public virtual void AddFieldConfigListener(FieldConfigListener listener)
    {
        this.listeners.Add(listener);
    }
}