using Lucene.Analysis;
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
using System.Collections;
using System.Runtime.CompilerServices;
using System.Reflection;

namespace Lucene.Util;
public class AttributeSource
{
    /// <summary>
    /// This class holds the state of an AttributeSource.
    /// </summary>
    /// <remarks>
    /// @see#captureState
    /// @see#restoreState
    /// </remarks>
    public sealed class State : ICloneable
    {
        internal AttributeImpl attribute;
        internal State next;
        public State Clone()
        {
            State clone = new State();
            clone.attribute = attribute.Clone();
            if (next != null)
            {
                clone.next = next.Clone();
            }

            return clone;
        }

        object System.ICloneable.Clone()
        {
            return Clone();
        }
    }

    // These two maps must always be in sync!!!
    // So they are private, final and read-only from the outside (read-only iterators)
    private readonly Dictionary<Type, AttributeImpl> attributes;
    private readonly Dictionary<Type, AttributeImpl> attributeImpls;
    private readonly State[] currentState;
    private readonly AttributeFactory factory;
    /// <summary>
    /// An AttributeSource using the default attribute factory {@link
    /// AttributeFactory#DEFAULT_ATTRIBUTE_FACTORY}.
    /// </summary>
    public AttributeSource() : this(AttributeFactory.DEFAULT_ATTRIBUTE_FACTORY)
    {
    }

    /// <summary>
    /// An AttributeSource that uses the same attributes as the supplied one.
    /// </summary>
    public AttributeSource(AttributeSource input)
    {
        Objects.RequireNonNull(input, "input AttributeSource must not be null");
        this.attributes = input.attributes;
        this.attributeImpls = input.attributeImpls;
        this.currentState = input.currentState;
        this.factory = input.factory;
    }

    /// <summary>
    /// An AttributeSource using the supplied {@link AttributeFactory} for creating new {@link
    /// Attribute} instances.
    /// </summary>
    public AttributeSource(AttributeFactory factory)
    {
        this.attributes = new LinkedHashMap<Type, AttributeImpl>();
        this.attributeImpls = new LinkedHashMap<Type,AttributeImpl>();
        this.currentState = new State[1];
        this.factory = Objects.RequireNonNull(factory, "AttributeFactory must not be null");
    }

    /// <summary>
    /// returns the used AttributeFactory.
    /// </summary>
    public AttributeFactory GetAttributeFactory()
    {
        return this.factory;
    }

    /// <summary>
    /// Returns a new iterator that iterates the attribute classes in the same order they were added
    /// in.
    /// </summary>
    public IEnumerator<Type> GetAttributeClassesIterator()
    {
        return Collections.UnmodifiableSet(attributes.KeySet()).GetEnumerator();
    }

    /// <summary>
    /// Returns a new iterator that iterates all unique Attribute implementations. This iterator may
    /// contain less entries that {@link #getAttributeClassesIterator}, if one instance implements more
    /// than one Attribute interface.
    /// </summary>
    public IEnumerator<AttributeImpl> GetAttributeImplsIterator()
    {
        State initState = GetCurrentState();
        if (initState != null)
        {
            return new AnonymousIEnumerator(initState);
        }
        else
        {
            return Collections.EmptySet<AttributeImpl>().GetEnumerator();
        }
    }

    private sealed class AnonymousIEnumerator : Java2CSAdapterIterator<AttributeImpl>
    {
        private State state;
        public void Remove()
        {
            throw new NotSupportedException();
        }

        public override AttributeImpl Next()
        {
            if (state == null)
                throw new NoSuchElementException();
            AttributeImpl att = state.attribute;
            state = state.next;
            return att;
        }

        public override bool HasNext()
        {
            return state != null;
        }

        private readonly State initState;
        public AnonymousIEnumerator(State initState)
        {
            this.initState = initState;
            state = initState;
        }
    }

    /// <summary>
    /// a cache that stores all interfaces for known implementation classes for performance (slow
    /// reflection)
    /// </summary>
    private static readonly AnonymousClassValue implInterfaces = new AnonymousClassValue();
    private sealed class AnonymousClassValue
    {
        private ConcurrentDictionary<Type, Type[]> CtorMap = new ConcurrentDictionary<Type, Type[]>();
        private Type[] ComputeValue(Type clazz)
        {
            HashSet<Type> intfSet = new LinkedHashSet<Type>();
            // find all interfaces that this attribute instance implements
            // and that extend the Attribute interface
            do
            {
                foreach (Type curInterface in clazz.GetInterfaces())
                {
                    if (curInterface != typeof(Lucene.Util.Attribute) && typeof(Lucene.Util.Attribute).IsAssignableFrom(curInterface))
                    {
                        intfSet.Add(curInterface.AsSubclass(typeof(Lucene.Util.Attribute)));
                    }
                }

                clazz = clazz.GetSuperclass();
            }
            while (clazz != null);
            Type[] a = intfSet.ToArray();
            return a;
        }
        public Type[] this[Type type]
        {
            get
            {
                return CtorMap.GetOrAdd(type, t => ComputeValue(t));
            }
        }
    }

    internal static Type[] GetAttributeInterfaces(Type clazz)
    {
        return implInterfaces[clazz];
    }

    /// <summary>
    /// <b>Expert:</b> Adds a custom AttributeImpl instance with one or more Attribute interfaces.
    /// 
    /// <p><b>NOTE:</b> It is not guaranteed, that <code>att</code> is added to the <code>
    /// AttributeSource</code>, because the provided attributes may already exist. You should always
    /// retrieve the wanted attributes using {@link #getAttribute} after adding with this method and
    /// cast to your class. The recommended way to use custom implementations is using an {@link
    /// AttributeFactory}.
    /// 
    /// <p>This method will only add the Attribute interfaces directly implemented by the class and its
    /// super classes.
    /// </summary>
    public void AddAttributeImpl(AttributeImpl att)
    {
        Type clazz = att.GetType();
        if (attributeImpls.ContainsKey(clazz))
            return;
        // add all interfaces of this AttributeImpl to the maps
        foreach (Type curInterface in GetAttributeInterfaces(clazz))
        {
            // Attribute is a superclass of this interface
            if (!attributes.ContainsKey(curInterface))
            {
                // invalidate state to force recomputation in captureState()
                this.currentState[0] = null;
                attributes.Put(curInterface, att);
                attributeImpls.Put(clazz, att);
            }
        }
    }

    /// <summary>
    /// The caller must pass in a Class&lt;? extends Attribute&gt; value. This method first checks if
    /// an instance of that class is already in this AttributeSource and returns it. Otherwise a new
    /// instance is created, added to this AttributeSource and returned.
    /// </summary>
    public T AddAttribute<T>(Type attClass)
        where T : Lucene.Util.Attribute
    {
        AttributeImpl attImpl = attributes.GetValueOrDefault(attClass);
        if (attImpl == null)
        {
            if (!(attClass.IsInterface && typeof(Lucene.Util.Attribute).IsAssignableFrom(attClass)))
            {
                throw new ArgumentException("addAttribute() only accepts an interface that extends Attribute, but " + attClass.GetName() + " does not fulfil this contract.");
            }

            AddAttributeImpl(attImpl = this.factory.CreateAttributeInstance(attClass));
        }

        return attClass.Cast<T>(attImpl);
    }


    public T AddAttribute<T>()
        where T : Lucene.Util.Attribute
    {
        return AddAttribute<T>(typeof(T));
    }

    /// <summary>
    /// Returns true, iff this AttributeSource has any attributes
    /// </summary>
    public bool HasAttributes()
    {
        return !this.attributes.IsEmpty();
    }

    /// <summary>
    /// The caller must pass in a Class&lt;? extends Attribute&gt; value. Returns true, iff this
    /// AttributeSource contains the passed-in Attribute.
    /// </summary>
    public bool HasAttribute(Type attClass)
    {
        return this.attributes.ContainsKey(attClass);
    }

    /// <summary>
    /// Returns the instance of the passed in Attribute contained in this AttributeSource
    /// 
    /// <p>The caller must pass in a Class&lt;? extends Attribute&gt; value.
    /// </summary>
    /// <returns>instance of the passed in Attribute, or {@code null} if this AttributeSource does not
    ///     contain the Attribute. It is recommended to always use {@link #addAttribute} even in
    ///     consumers of TokenStreams, because you cannot know if a specific TokenStream really uses a
    ///     specific Attribute. {@link #addAttribute} will automatically make the attribute available.
    ///     If you want to only use the attribute, if it is available (to optimize consuming), use
    ///     {@link #hasAttribute}.</returns>
    public T GetAttribute<T>(Type attClass)
        where T : Lucene.Util.Attribute
    {
        return attClass.Cast<T>(attributes.GetValueOrDefault(attClass));
    }

    private State GetCurrentState()
    {
        State s = currentState[0];
        if (s != null || !HasAttributes())
        {
            return s;
        }

        State c = s = currentState[0] = new State();
        IEnumerator<AttributeImpl> it = attributeImpls.Values().GetEnumerator();
        c.attribute = it.Next();
        while (it.MoveNext())
        {
            c.next = new State();
            c = c.next;
            c.attribute = it.Current;
        }

        return s;
    }

    /// <summary>
    /// Resets all Attributes in this AttributeSource by calling {@link AttributeImpl#clear()} on each
    /// Attribute implementation.
    /// </summary>
    public void ClearAttributes()
    {
        for (State state = GetCurrentState(); state != null; state = state.next)
        {
            state.attribute.Clear();
        }
    }

    /// <summary>
    /// Resets all Attributes in this AttributeSource by calling {@link AttributeImpl#end()} on each
    /// Attribute implementation.
    /// </summary>
    public void EndAttributes()
    {
        for (State state = GetCurrentState(); state != null; state = state.next)
        {
            state.attribute.End();
        }
    }

    /// <summary>
    /// Removes all attributes and their implementations from this AttributeSource.
    /// </summary>
    public void RemoveAllAttributes()
    {
        attributes.Clear();
        attributeImpls.Clear();
    }

    /// <summary>
    /// Captures the state of all Attributes. The return value can be passed to {@link #restoreState}
    /// to restore the state of this or another AttributeSource.
    /// 
    /// <p>Be careful, this method comes with a cost of deep copying all attributes in the source.
    /// </summary>
    public State CaptureState()
    {
        State state = this.GetCurrentState();
        return (state == null) ? null : state.Clone();
    }

    /// <summary>
    /// Restores this state by copying the values of all attribute implementations that this state
    /// contains into the attributes implementations of the targetStream. The targetStream must contain
    /// a corresponding instance for each argument contained in this state (e.g. it is not possible to
    /// restore the state of an AttributeSource containing a TermAttribute into a AttributeSource using
    /// a Token instance as implementation).
    /// 
    /// <p>Note that this method does not affect attributes of the targetStream that are not contained
    /// in this state. In other words, if for example the targetStream contains an OffsetAttribute, but
    /// this state doesn't, then the value of the OffsetAttribute remains unchanged. It might be
    /// desirable to reset its value to the default, in which case the caller should first call {@link
    /// TokenStream#clearAttributes()} on the targetStream.
    /// </summary>
    public void RestoreState(State state)
    {
        if (state == null)
            return;
        do
        {
            AttributeImpl? targetImpl = attributeImpls.GetValueOrDefault(state.attribute.GetType());
            if (targetImpl == null)
            {
                throw new ArgumentException("State contains AttributeImpl of type " + state.attribute.GetType().GetName() + " that is not in in this AttributeSource");
            }

            state.attribute.CopyTo(targetImpl);
            state = state.next;
        }
        while (state != null);
    }

    public override int GetHashCode()
    {
        int code = 0;
        for (State state = GetCurrentState(); state != null; state = state.next)
        {
            code = code * 31 + state.attribute.GetHashCode();
        }

        return code;
    }

    public override bool Equals(object obj)
    {
        if (obj == this)
        {
            return true;
        }

        if (obj is AttributeSource other)
        {
            if (HasAttributes())
            {
                if (!other.HasAttributes())
                {
                    return false;
                }

                if (this.attributeImpls.Count != other.attributeImpls.Count)
                {
                    return false;
                }

                // it is only equal if all attribute impls are the same in the same order
                State thisState = this.GetCurrentState();
                State otherState = other.GetCurrentState();
                while (thisState != null && otherState != null)
                {
                    if (otherState.attribute.GetType() != thisState.attribute.GetType() || !otherState.attribute.Equals(thisState.attribute))
                    {
                        return false;
                    }

                    thisState = thisState.next;
                    otherState = otherState.next;
                }

                return true;
            }
            else
            {
                return !other.HasAttributes();
            }
        }
        else
        {
            return false;
        }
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
        ReflectWith(new AnonymousAttributeReflector(buffer, prependAttClass).Reflect);
        return buffer.ToString();
    }

    private sealed class AnonymousAttributeReflector
    {
        private StringBuilder buffer;
        private bool prependAttClass;

        public AnonymousAttributeReflector(StringBuilder buffer, bool prependAttClass)
        {
            this.buffer = buffer;
            this.prependAttClass = prependAttClass;
        }

        public void Reflect(Type attClass, string key, object value)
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
        }
    }

    /// <summary>
    /// This method is for introspection of attributes, it should simply add the key/values this
    /// AttributeSource holds to the given {@link AttributeReflector}.
    /// 
    /// <p>This method iterates over all Attribute implementations and calls the corresponding {@link
    /// AttributeImpl#reflectWith} method.
    /// </summary>
    /// <remarks>@seeAttributeImpl#reflectWith</remarks>
    public void ReflectWith(AttributeReflector reflector)
    {
        for (State state = GetCurrentState(); state != null; state = state.next)
        {
            state.attribute.ReflectWith(reflector);
        }
    }

    /// <summary>
    /// Performs a clone of all {@link AttributeImpl} instances returned in a new {@code
    /// AttributeSource} instance. This method can be used to e.g. create another TokenStream with
    /// exactly the same attributes (using {@link #AttributeSource(AttributeSource)}). You can also use
    /// it as a (non-performant) replacement for {@link #captureState}, if you need to look into /
    /// modify the captured state.
    /// </summary>
    public AttributeSource CloneAttributes()
    {
        AttributeSource clone = new AttributeSource(this.factory);
        if (HasAttributes())
        {
            // first clone the impls
            for (State state = GetCurrentState(); state != null; state = state.next)
            {
                clone.attributeImpls.Put(state.attribute.GetType(), state.attribute.Clone());
            }

            // now the interfaces
            foreach (KeyValuePair<Type, AttributeImpl> entry in this.attributes.EntrySet())
            {
                clone.attributes.Put(entry.GetKey(), clone.attributeImpls[entry.GetValue().GetType()]);
            }
        }

        return clone;
    }

    /// <summary>
    /// Copies the contents of this {@code AttributeSource} to the given target {@code
    /// AttributeSource}. The given instance has to provide all {@link Attribute}s this instance
    /// contains. The actual attribute implementations must be identical in both {@code
    /// AttributeSource} instances; ideally both AttributeSource instances should use the same {@link
    /// AttributeFactory}. You can use this method as a replacement for {@link #restoreState}, if you
    /// use {@link #cloneAttributes} instead of {@link #captureState}.
    /// </summary>
    public void CopyTo(AttributeSource target)
    {
        for (State state = GetCurrentState(); state != null; state = state.next)
        {
            AttributeImpl targetImpl = target.attributeImpls.GetValueOrDefault(state.attribute.GetType());
            if (targetImpl == null)
            {
                throw new ArgumentException("This AttributeSource contains AttributeImpl of type " + state.attribute.GetType().GetName() + " that is not in the target");
            }

            state.attribute.CopyTo(targetImpl);
        }
    }

    /// <summary>
    /// Returns a string consisting of the class's simple name, the hex representation of the identity
    /// hash code, and the current reflection of all attributes.
    /// </summary>
    /// <remarks>@see#reflectAsString(boolean)</remarks>
    public override string ToString()
    {
        return GetType().GetSimpleName() + '@' + Integer.ToHexString(RuntimeHelpers.GetHashCode(this)) + " " + ReflectAsString(false);
    }
}