using System.Collections.Concurrent;
using System.Reflection;

namespace Lucene.Util;

/// <summary>
/// An AttributeFactory creates instances of <see cref="AttributeImpl"/>s.
/// </summary>
public abstract class AttributeFactory
{
    /// <summary>
    /// Returns an <see cref="AttributeImpl"/> for the supplied <see cref="IAttribute"/> interface class.
    /// </summary>
    /// <exception cref="Exception">A wrapper runtime exception thrown if the constructor of
    ///     the attribute class throws a checked exception. Note that attributes should not throw or
    ///     declare checked exceptions; this may be verified and fail early in the future.</exception>
    public abstract AttributeImpl CreateAttributeInstance(Type attClass);
    /// <summary>
    /// Returns a correctly typed <c>MethodHandle</c> for the no-arg ctor of the given class.
    /// </summary>
    internal static ConstructorInfo FindAttributeImplCtor(Type clazz)
    {
        try
        {
            return clazz.GetConstructor(new Type[0]);
        }
        catch (NoSuchMethodException e)
        {
            throw new ArgumentException("Cannot lookup accessible no-arg constructor for: " + clazz.GetName(), e);
        }
    }

    //private static readonly MethodHandles.Lookup lookup = MethodHandles.PublicLookup();
    //private static readonly MethodType NO_ARG_CTOR = MethodType.GetMethodType(typeof(void));
    //private static readonly MethodType NO_ARG_RETURNING_ATTRIBUTEIMPL = MethodType.GetMethodType(typeof(AttributeImpl));
    /// <summary>
    /// This is the default factory that creates <see cref="AttributeImpl"/>s using the class name of the
    /// supplied <see cref="IAttribute"/> interface class by taking the <c>I</c> off its name.
    /// </summary>
    public static readonly AttributeFactory DEFAULT_ATTRIBUTE_FACTORY = new ReflectingAttributeFactory();
    private sealed class ReflectingAttributeFactory : AttributeFactory
    {
        private readonly AnonymousClassValue constructors;
        internal ReflectingAttributeFactory()
        {
            constructors = new AnonymousClassValue(this);
        }

        private sealed class AnonymousClassValue
        {
            private ConcurrentDictionary<Type, ConstructorInfo> CtorMap = new ConcurrentDictionary<Type, ConstructorInfo>();
            private ConstructorInfo ComputeValue(Type attClass)
            {
                return FindAttributeImplCtor(this.pclass.FindImplClass(attClass.AsSubclass(typeof(IAttribute))));
            }

            public ConstructorInfo this[Type type]
            {
                get
                {
                    return CtorMap.GetOrAdd(type, t => ComputeValue(t));
                }
            }

            private readonly ReflectingAttributeFactory pclass;
            public AnonymousClassValue(ReflectingAttributeFactory pclass)
            {
                this.pclass = pclass;
            }
        }

        public override AttributeImpl CreateAttributeInstance(Type attClass)
        {
            return (AttributeImpl)constructors[attClass].Invoke(BindingFlags.DoNotWrapExceptions, null, null, null);
        }

        private Type FindImplClass(Type attClass)
        {
            try
            {
                // ICharTermAttribute is implemented by CharTermAttribute beside it
                string name = attClass.GetName();
                return Class.ForName(name.Remove(name.LastIndexOfAny(['.', '+']) + 1, 1), true, attClass.GetClassLoader()).AsSubclass(typeof(AttributeImpl));
            }
            catch (ClassNotFoundException cnfe)
            {
                throw new ArgumentException("Cannot find implementing class for: " + attClass.GetName(), cnfe);
            }
        }
    }

    /// <summary>
    /// <b>Expert</b>: AttributeFactory returning an instance of the given <c>clazz</c> for the
    /// attributes it implements. For all other attributes it calls the given delegate factory as
    /// fallback. This class can be used to prefer a specific <c>AttributeImpl</c> which combines
    /// multiple attributes over separate classes.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract class StaticImplementationAttributeFactory<A> : AttributeFactory
        where A : AttributeImpl
    {
        private readonly AttributeFactory @delegate;
        private readonly Type clazz;
        /// <summary>
        /// <b>Expert</b>: Creates an AttributeFactory returning <c>clazz</c> as instance for the
        /// attributes it implements and for all other attributes calls the given delegate factory.
        /// </summary>
        protected StaticImplementationAttributeFactory(AttributeFactory @delegate, Type clazz)
        {
            this.@delegate = @delegate;
            this.clazz = clazz;
        }

        public override AttributeImpl CreateAttributeInstance(Type attClass)
        {
            return attClass.IsAssignableFrom(clazz) ? CreateInstance() : @delegate.CreateAttributeInstance(attClass);
        }

        /// <summary>
        /// Creates an instance of <c>A</c>.
        /// </summary>
        protected abstract A CreateInstance();
        public override bool Equals(object other)
        {
            if (this == other)
                return true;
            if (other == null || other.GetType() != this.GetType())
                return false;
            StaticImplementationAttributeFactory<A> af = (StaticImplementationAttributeFactory<A>)other;
            return this.@delegate.Equals(af.@delegate) && this.clazz == af.clazz;
        }

        public override int GetHashCode()
        {
            return 31 * @delegate.GetHashCode() + clazz.GetHashCode();
        }
    }

    /// <summary>
    /// <para>
    /// Returns an AttributeFactory returning an instance of the given <c>clazz</c> for the attributes
    /// it implements. The given <c>clazz</c> must have a public no-arg constructor. For all other
    /// attributes it calls the given delegate factory as fallback. This method can be used to prefer a
    /// specific <c>AttributeImpl</c> which combines multiple attributes over separate classes.
    /// </para>
    /// <para>
    /// Please save instances created by this method in a static final field, because on each call,
    /// this does reflection for creating a <c>MethodHandle</c>.
    /// </para>
    /// </summary>
    public static AttributeFactory GetStaticImplementation<A>(AttributeFactory @delegate, Type clazz)
        where A : AttributeImpl
    {
        ConstructorInfo constr = FindAttributeImplCtor(clazz);
        return new AnonymousStaticImplementationAttributeFactory<A>(@delegate, clazz, constr);
    }

    private sealed class AnonymousStaticImplementationAttributeFactory<A> : StaticImplementationAttributeFactory<A>
        where A : AttributeImpl
    {
        protected override A CreateInstance()
        {
            return (A)constr.Invoke(BindingFlags.DoNotWrapExceptions, null, null, null);
        }

        private readonly ConstructorInfo constr;
        public AnonymousStaticImplementationAttributeFactory(AttributeFactory @delegate, Type clazz, ConstructorInfo constr) : base(@delegate, clazz)
        {
            this.constr = constr;
        }
    }
}
