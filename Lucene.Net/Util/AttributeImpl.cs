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

namespace Lucene.Util;
public abstract class AttributeImpl : ICloneable, Lucene.Util.Attribute
{
    /// <summary>
    /// Clears the values in this AttributeImpl and resets it to its default value. If this
    /// implementation implements more than one Attribute interface it clears all.
    /// </summary>
    public abstract void Clear();
    /// <summary>
    /// Clears the values in this AttributeImpl and resets it to its value at the end of the field. If
    /// this implementation implements more than one Attribute interface it clears all.
    /// 
    /// <p>The default implementation simply calls {@link #clear()}
    /// </summary>
    public virtual void End()
    {
        Clear();
    }

    /// <summary>
    /// This method returns the current attribute values as a string in the following format by calling
    /// the {@link #reflectWith(AttributeReflector)} method:
    /// 
    /// <ul>
    ///   <li><em>iff {@code prependAttClass=true}:</em> {@code
    ///       "AttributeClass#key=value,AttributeClass#key=value"}
    ///   <li><em>iff {@code prependAttClass=false}:</em> {@code "key=value,key=value"}
    /// </ul>
    /// </summary>
    /// <remarks>@see#reflectWith(AttributeReflector)</remarks>
    public string ReflectAsString(bool prependAttClass)
    {
        StringBuilder buffer = new StringBuilder();
        ReflectWith(((attClass, key, value) =>
        {
            if (buffer.Length() > 0)
            {
                buffer.Append(',');
            }

            if (prependAttClass)
            {
                buffer.Append(attClass.GetName()).Append('#');
            }

            buffer.Append(key).Append('=').Append((value == null) ? "null" : value);
        }));
        return buffer.ToString();
    }

    /// <summary>
    /// This method is for introspection of attributes, it should simply add the key/values this
    /// attribute holds to the given {@link AttributeReflector}.
    /// 
    /// <p>Implementations look like this (e.g. for a combined attribute implementation):
    /// 
    /// <pre><code class="language-java">
    ///   public void reflectWith(AttributeReflector reflector) {
    ///     reflector.reflect(CharTermAttribute.class, "term", term());
    ///     reflector.reflect(PositionIncrementAttribute.class, "positionIncrement", getPositionIncrement());
    ///   }
    /// </code></pre>
    /// 
    /// <p>If you implement this method, make sure that for each invocation, the same set of {@link
    /// Attribute} interfaces and keys are passed to {@link AttributeReflector#reflect} in the same
    /// order, but possibly different values. So don't automatically exclude e.g. {@code null}
    /// properties!
    /// </summary>
    /// <remarks>@see#reflectAsString(boolean)</remarks>
    public abstract void ReflectWith(AttributeReflector reflector);
    /// <summary>
    /// Copies the values from this Attribute into the passed-in target attribute. The target
    /// implementation must support all the Attributes this implementation supports.
    /// </summary>
    public abstract void CopyTo(AttributeImpl target);
    /// <summary>
    /// In most cases the clone is, and should be, deep in order to be able to properly capture the
    /// state of all attributes.
    /// </summary>
    public virtual AttributeImpl Clone()
    {
        AttributeImpl clone = null;
        try
        {
            clone = (AttributeImpl)(base.MemberwiseClone());
        }
        catch (CloneNotSupportedException e)
        {
            // shouldn't happen
            throw new Exception(nameof(CloneNotSupportedException), e);
        }

        return clone;
    }

    object System.ICloneable.Clone()
    {
        return Clone();
    }
}