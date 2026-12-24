using Lucene.Index;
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

namespace Lucene.QueryParsers.Flexible.Standard.Config;

/// <summary>
/// This class holds the configuration used to parse numeric queries and create <see cref="PointValues"/>
/// queries.
/// </summary>
/// <seealso cref="PointValues"/>
/// <seealso cref="NumberFormat"/>
public class PointsConfig
{
    private NumberFormat format;
    private Type type;
    /// <summary>
    /// Constructs a <see cref="PointsConfig"/> object.
    /// </summary>
    /// <param name="format">the <see cref="NumberFormat"/> used to parse a <see cref="string"/> to <see cref="Number"/></param>
    /// <param name="type">the numeric type used to index the numeric values</param>
    /// <seealso cref="PointsConfig.SetNumberFormat(NumberFormat)"/>
    public PointsConfig(NumberFormat format, Type type)
    {
        SetNumberFormat(format);
        SetType(type);
    }

    /// <summary>
    /// Returns the <see cref="NumberFormat"/> used to parse a <see cref="string"/> to <see cref="Number"/>
    /// </summary>
    /// <returns>the <see cref="NumberFormat"/> used to parse a <see cref="string"/> to <see cref="Number"/></returns>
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
    /// Sets the <see cref="NumberFormat"/> used to parse a <see cref="string"/> to <see cref="Number"/>
    /// </summary>
    /// <param name="format">the <see cref="NumberFormat"/> used to parse a <see cref="string"/> to <see cref="Number"/>, must
    ///     not be <c>null</c></param>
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
