using Lucene.Index;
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

namespace Lucene.Queryparser.Flexible.Standard.Config;

public class PointsConfig
{
    private NumberFormat format;
    private Type type;
    /// <summary>
    /// Constructs a {@link PointsConfig} object.
    /// </summary>
    /// <param name = "format">the {@link NumberFormat} used to parse a {@link String} to {@link Number}</param>
    /// <param name = "type">the numeric type used to index the numeric values</param>
    /// <remarks>@seePointsConfig#setNumberFormat(NumberFormat)</remarks>
    public PointsConfig(NumberFormat format, Type type)
    {
        SetNumberFormat(format);
        SetType(type);
    }

    /// <summary>
    /// Returns the {@link NumberFormat} used to parse a {@link String} to {@link Number}
    /// </summary>
    /// <returns>the {@link NumberFormat} used to parse a {@link String} to {@link Number}</returns>
    public virtual NumberFormat GetNumberFormat()
    {
        return format;
    }

    /// <summary>
    /// Returns the numeric type used to index the numeric values
    /// </summary>
    /// <returns>the numeric type used to index the numeric values</returns>
    public virtual Type GetType()
    {
        return type;
    }

    /// <summary>
    /// Sets the numeric type used to index the numeric values
    /// </summary>
    /// <param name = "type">the numeric type used to index the numeric values</param>
    public virtual void SetType(Type type)
    {
        if (type == null)
        {
            throw new ArgumentException("type must not be null!");
        }

        if (typeof(int).Equals(type) == false && typeof(long).Equals(type) == false && typeof(float).Equals(type) == false && typeof(double).Equals(type) == false)
        {
            throw new ArgumentException("unsupported numeric type: " + type);
        }

        this.type = type;
    }

    /// <summary>
    /// Sets the {@link NumberFormat} used to parse a {@link String} to {@link Number}
    /// </summary>
    /// <param name = "format">the {@link NumberFormat} used to parse a {@link String} to {@link Number}, must
    ///     not be <code>null</code></param>
    public virtual void SetNumberFormat(NumberFormat format)
    {
        if (format == null)
        {
            throw new ArgumentException("format must not be null!");
        }

        this.format = format;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 1;
        result = prime * result + format.GetHashCode();
        result = prime * result + type.GetHashCode();
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null)
            return false;
        if (GetType() != obj.GetType())
            return false;
        PointsConfig other = (PointsConfig)(obj);
        if (!format.Equals(other.format))
            return false;
        if (!type.Equals(other.type))
            return false;
        return true;
    }
}
