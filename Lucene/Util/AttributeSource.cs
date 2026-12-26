using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text;

namespace Lucene.Util;

/// <summary>
/// An AttributeSource contains a list of different <see cref="AttributeImpl"/>s, and methods to add and
/// get them. There can only be a single instance of an attribute in the same AttributeSource
/// instance. This is ensured by passing in the actual type of the Attribute (Class&lt;Attribute&gt;)
/// to the <c>AddAttribute(Class)</c>, which then checks if an instance of that type is already
/// present. If yes, it returns the instance, otherwise it creates a new instance and returns it.
/// </summary>
public class AttributeSource
{
    /// <summary>
    /// This class holds the state of an AttributeSource.
    /// </summary>
    /// <seealso cref="CaptureState"/>
    /// <seealso cref="RestoreState"/>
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

        object ICloneable.Clone()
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
    /// An AttributeSource using the default attribute factory <see cref="AttributeFactory.DefaultAttributeFactory"/>.
    /// </summary>
    public AttributeSource() : this(AttributeFactory.DefaultAttributeFactory)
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
    /// An AttributeSource using the supplied <see cref="AttributeFactory"/> for creating new <see cref="IAttribute"/> instances.
    /// </summary>
    public AttributeSource(AttributeFactory factory)
    {
        this.attributes = new LinkedHashMap<Type, AttributeImpl>();
        this.attributeImpls = new LinkedHashMap<Type, AttributeImpl>();
        this.currentState = new State[1];
        this.factory = Objects.RequireNonNull(factory, "AttributeFactory must not be null");
    }

    /// <summary>
    /// returns the used AttributeFactory.
    /// </summary>
    public AttributeFactory AttributeFactory => this.factory;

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
    /// contain less entries that <see cref="GetAttributeClassesIterator"/>, if one instance implements more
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

    private sealed class AnonymousIEnumerator : JavaIteratorAdapter<AttributeImpl>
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

        public AnonymousIEnumerator(State initState)
        {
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
                    if (curInterface != typeof(IAttribute) && typeof(IAttribute).IsAssignableFrom(curInterface))
                    {
                        intfSet.Add(curInterface.AsSubclass(typeof(IAttribute)));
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
    /// <para>
    /// <b>Expert:</b> Adds a custom AttributeImpl instance with one or more Attribute interfaces.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> It is not guaranteed, that <c>att</c> is added to the <c>AttributeSource</c>, because the provided attributes may already exist. You should always
    /// retrieve the wanted attributes using <see cref="GetAttribute"/> after adding with this method and
    /// cast to your class. The recommended way to use custom implementations is using an <see cref="AttributeFactory"/>.
    /// </para>
    /// <para>
    /// This method will only add the Attribute interfaces directly implemented by the class and its
    /// super classes.
    /// </para>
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
    public IAttribute AddAttribute(Type attClass)
    {
        AttributeImpl attImpl = attributes.GetValueOrDefault(attClass);
        if (attImpl == null)
        {
            if (!(attClass.IsInterface && typeof(IAttribute).IsAssignableFrom(attClass)))
            {
                throw new ArgumentException("addAttribute() only accepts an interface that extends Attribute, but " + attClass.GetName() + " does not fulfil this contract.");
            }

            AddAttributeImpl(attImpl = this.factory.CreateAttributeInstance(attClass));
        }

        return attClass.Cast<IAttribute>(attImpl);
    }

    /// <summary>
    /// Checks if an instance of <typeparamref name="T"/> is already in this AttributeSource and returns it.
    /// Otherwise a new instance is created, added to this AttributeSource and returned.
    /// </summary>
    public T AddAttribute<T>()
        where T : IAttribute
    {
        return (T)AddAttribute(typeof(T));
    }

    /// <summary>
    /// Returns true, iff this AttributeSource has any attributes
    /// </summary>
    public bool HasAttributes => !this.attributes.IsEmpty();

    /// <summary>
    /// The caller must pass in a Class&lt;? extends Attribute&gt; value. Returns true, iff this
    /// AttributeSource contains the passed-in Attribute.
    /// </summary>
    public bool HasAttribute(Type attClass)
    {
        return this.attributes.ContainsKey(attClass);
    }

    /// <summary>
    /// Returns true, iff this AttributeSource contains <typeparamref name="T"/>.
    /// </summary>
    public bool HasAttribute<T>()
        where T : IAttribute
    {
        return HasAttribute(typeof(T));
    }

    /// <summary>
    /// <para>
    /// Returns the instance of the passed in Attribute contained in this AttributeSource
    /// </para>
    /// <para>
    /// The caller must pass in a Class&lt;? extends Attribute&gt; value.
    /// </para>
    /// </summary>
    /// <returns>instance of the passed in Attribute, or <c>null</c> if this AttributeSource does not
    ///     contain the Attribute. It is recommended to always use <see cref="AddAttribute{T}()"/> even in
    ///     consumers of TokenStreams, because you cannot know if a specific TokenStream really uses a
    ///     specific Attribute. <see cref="AddAttribute{T}()"/> will automatically make the attribute available.
    ///     If you want to only use the attribute, if it is available (to optimize consuming), use
    ///     <see cref="HasAttribute{T}()"/>.</returns>
    public IAttribute GetAttribute(Type attClass)
    {
        return attClass.Cast<IAttribute>(attributes.GetValueOrDefault(attClass));
    }

    /// <summary>
    /// Returns the instance of <typeparamref name="T"/> contained in this AttributeSource, or <c>null</c> if absent.
    /// </summary>
    public T GetAttribute<T>()
        where T : IAttribute
    {
        return (T)GetAttribute(typeof(T));
    }

    private State GetCurrentState()
    {
        State s = currentState[0];
        if (s != null || !HasAttributes)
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
    /// Resets all Attributes in this AttributeSource by calling <see cref="AttributeImpl.Clear()"/> on each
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
    /// Resets all Attributes in this AttributeSource by calling <see cref="AttributeImpl.End()"/> on each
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
    /// <para>
    /// Captures the state of all Attributes. The return value can be passed to <see cref="RestoreState"/>
    /// to restore the state of this or another AttributeSource.
    /// </para>
    /// <para>
    /// Be careful, this method comes with a cost of deep copying all attributes in the source.
    /// </para>
    /// </summary>
    public State CaptureState()
    {
        State state = this.GetCurrentState();
        return (state == null) ? null : state.Clone();
    }

    /// <summary>
    /// <para>
    /// Restores this state by copying the values of all attribute implementations that this state
    /// contains into the attributes implementations of the targetStream. The targetStream must contain
    /// a corresponding instance for each argument contained in this state (e.g. it is not possible to
    /// restore the state of an AttributeSource containing a TermAttribute into a AttributeSource using
    /// a Token instance as implementation).
    /// </para>
    /// <para>
    /// Note that this method does not affect attributes of the targetStream that are not contained
    /// in this state. In other words, if for example the targetStream contains an OffsetAttribute, but
    /// this state doesn't, then the value of the OffsetAttribute remains unchanged. It might be
    /// desirable to reset its value to the default, in which case the caller should first call <c>Lucene.Analysis.TokenStream.ClearAttributes()</c> on the targetStream.
    /// </para>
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
            if (HasAttributes)
            {
                if (!other.HasAttributes)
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
                return !other.HasAttributes;
            }
        }
        else
        {
            return false;
        }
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
    /// <para>
    /// This method is for introspection of attributes, it should simply add the key/values this
    /// AttributeSource holds to the given <see cref="AttributeReflector"/>.
    /// </para>
    /// <para>
    /// This method iterates over all Attribute implementations and calls the corresponding <see cref="AttributeImpl.ReflectWith"/> method.
    /// </para>
    /// </summary>
    /// <seealso cref="AttributeImpl.ReflectWith"/>
    public void ReflectWith(AttributeReflector reflector)
    {
        for (State state = GetCurrentState(); state != null; state = state.next)
        {
            state.attribute.ReflectWith(reflector);
        }
    }

    /// <summary>
    /// Performs a clone of all <see cref="AttributeImpl"/> instances returned in a new <c>AttributeSource</c> instance. This method can be used to e.g. create another TokenStream with
    /// exactly the same attributes (using <see cref="AttributeSource"/>). You can also use
    /// it as a (non-performant) replacement for <see cref="CaptureState"/>, if you need to look into /
    /// modify the captured state.
    /// </summary>
    public AttributeSource CloneAttributes()
    {
        AttributeSource clone = new AttributeSource(this.factory);
        if (HasAttributes)
        {
            // first clone the impls
            for (State state = GetCurrentState(); state != null; state = state.next)
            {
                clone.attributeImpls.Put(state.attribute.GetType(), state.attribute.Clone());
            }

            // now the interfaces
            foreach (KeyValuePair<Type, AttributeImpl> entry in this.attributes.GetEntrySet())
            {
                clone.attributes.Put(entry.GetKey(), clone.attributeImpls[entry.GetValue().GetType()]);
            }
        }

        return clone;
    }

    /// <summary>
    /// Copies the contents of this <c>AttributeSource</c> to the given target <c>AttributeSource</c>. The given instance has to provide all <see cref="IAttribute"/>s this instance
    /// contains. The actual attribute implementations must be identical in both <c>AttributeSource</c> instances; ideally both AttributeSource instances should use the same <see cref="AttributeFactory"/>. You can use this method as a replacement for <see cref="RestoreState"/>, if you
    /// use <see cref="CloneAttributes"/> instead of <see cref="CaptureState"/>.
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
    /// <seealso cref="ReflectAsString(bool)"/>
    public override string ToString()
    {
        return GetType().GetSimpleName() + '@' + Integer.ToHexString(RuntimeHelpers.GetHashCode(this)) + " " + ReflectAsString(false);
    }
}
