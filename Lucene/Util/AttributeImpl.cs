using System.Text;

namespace Lucene.Util;

/// <summary>
/// <para>
/// Base class for Attributes that can be added to a <c>Lucene.Util.AttributeSource</c>.
/// </para>
/// <para>
/// Attributes are used to add data in a dynamic, yet type-safe way to a source of usually
/// streamed objects, e. g. a <c>Lucene.Analysis.TokenStream</c>.
/// </para>
/// <para>
/// All implementations must list all implemented <see cref="IAttribute"/> interfaces in their <c>implements</c> clause. <c>AttributeSource</c> reflectively identifies all attributes and makes them
/// available to consumers like <c>TokenStream</c>s.
/// </para>
/// </summary>
public abstract class AttributeImpl : ICloneable, IAttribute
{
    /// <summary>
    /// Clears the values in this AttributeImpl and resets it to its default value. If this
    /// implementation implements more than one Attribute interface it clears all.
    /// </summary>
    public abstract void Clear();
    /// <summary>
    /// <para>
    /// Clears the values in this AttributeImpl and resets it to its value at the end of the field. If
    /// this implementation implements more than one Attribute interface it clears all.
    /// </para>
    /// <para>
    /// The default implementation simply calls <see cref="Clear()"/>
    /// </para>
    /// </summary>
    public virtual void End()
    {
        Clear();
    }

    /// <summary>
    /// This method returns the current attribute values as a string in the following format by calling
    /// the <see cref="ReflectWith(AttributeReflector)"/> method:
    ///
    /// <list type="bullet">
    /// <item><description><i>iff <c>prependAttClass=true</c>:</i> <c>"AttributeClass#key=value,AttributeClass#key=value"</c></description></item>
    /// <item><description><i>iff <c>prependAttClass=false</c>:</i> <c>"key=value,key=value"</c></description></item>
    /// </list>
    /// </summary>
    /// <seealso cref="ReflectWith(AttributeReflector)"/>
    public string ReflectAsString(bool prependAttClass)
    {
        StringBuilder buffer = new StringBuilder();
        ReflectWith((attClass, key, value) =>
        {
            if (buffer.Length > 0)
            {
                buffer.Append(',');
            }

            if (prependAttClass)
            {
                buffer.Append(attClass.GetName()).Append('#');
            }

            buffer.Append(key).Append('=').Append((value == null) ? "null" : value);
        });
        return buffer.ToString();
    }

    /// <summary>
    /// <para>
    /// This method is for introspection of attributes, it should simply add the key/values this
    /// attribute holds to the given <see cref="AttributeReflector"/>.
    /// </para>
    /// <para>
    /// Implementations look like this (e.g. for a combined attribute implementation):
    /// </para>
    /// <code>
    ///   public void reflectWith(AttributeReflector reflector) {
    ///     reflector.reflect(CharTermAttribute.class, "term", term());
    ///     reflector.reflect(PositionIncrementAttribute.class, "positionIncrement", getPositionIncrement());
    ///   }
    /// </code>
    /// <para>
    /// If you implement this method, make sure that for each invocation, the same set of <see cref="IAttribute"/> interfaces and keys are passed to <c>AttributeReflector.Reflect</c> in the same
    /// order, but possibly different values. So don't automatically exclude e.g. <c>null</c>
    /// properties!
    /// </para>
    /// </summary>
    /// <seealso cref="ReflectAsString(bool)"/>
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
            clone = (AttributeImpl)base.MemberwiseClone();
        }
        catch (CloneNotSupportedException e)
        {
            // shouldn't happen
            throw new Exception(nameof(CloneNotSupportedException), e);
        }

        return clone;
    }

    /// <summary>
    /// In most cases the clone is, and should be, deep in order to be able to properly capture the
    /// state of all attributes.
    /// </summary>
    object ICloneable.Clone()
    {
        return Clone();
    }
}
