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
/// This class represents a field configuration.
/// </summary>
public class FieldConfig : AbstractQueryConfig
{
    private string fieldName;
    /// <summary>
    /// Constructs a <see cref="FieldConfig"/>
    /// </summary>
    /// <param name="fieldName">the field name, it must not be null</param>
    /// <exception cref="ArgumentException">if the field name is null</exception>
    public FieldConfig(string fieldName)
    {
        if (fieldName == null)
        {
            throw new ArgumentException("field name must not be null!");
        }

        this.fieldName = fieldName;
    }

    /// <summary>
    /// Returns the field name this configuration represents.
    /// </summary>
    /// <returns>the field name</returns>
    public virtual string GetField()
    {
        return this.fieldName;
    }

    public override string ToString()
    {
        return "<fieldconfig name=\"" + this.fieldName + "\" configurations=\"" + base.ToString() + "\"/>";
    }
}
