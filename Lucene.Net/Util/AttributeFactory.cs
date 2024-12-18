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
using System.Reflection;

namespace Lucene.Util;
public abstract class AttributeFactory
{
    /// <summary>
    /// Returns an {@link AttributeImpl} for the supplied {@link Attribute} interface class.
    /// </summary>
    /// <exception cref = "UndeclaredThrowableException">A wrapper runtime exception thrown if the constructor of
    ///     the attribute class throws a checked exception. Note that attributes should not throw or
    ///     declare checked exceptions; this may be verified and fail early in the future.</exception>
    public abstract AttributeImpl CreateAttributeInstance(Type attClass);
    /// <summary>
    /// Returns a correctly typed {@link MethodHandle} for the no-arg ctor of the given class.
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
        catch (IllegalAccessException e)
        {
            throw new ArgumentException("Cannot lookup accessible no-arg constructor for: " + clazz.GetName(), e);
        }
    }

    //private static readonly MethodHandles.Lookup lookup = MethodHandles.PublicLookup();
    //private static readonly MethodType NO_ARG_CTOR = MethodType.GetMethodType(typeof(void));
    //private static readonly MethodType NO_ARG_RETURNING_ATTRIBUTEIMPL = MethodType.GetMethodType(typeof(AttributeImpl));
    /// <summary>
    /// This is the default factory that creates {@link AttributeImpl}s using the class name of the
    /// supplied {@link Attribute} interface class by appending <code>Impl</code> to it.
    /// </summary>
    public static readonly AttributeFactory DEFAULT_ATTRIBUTE_FACTORY = new DefaultAttributeFactory();
    private sealed class DefaultAttributeFactory : AttributeFactory
    {
        private readonly ClassValue<MethodHandle> constructors = new AnonymousClassValue();
        private sealed class AnonymousClassValue : ClassValue
        {
            private ConcurrentDictionary<Type, ConstructorInfo> CtorMap = new ConcurrentDictionary<Type, ConstructorInfo>();
            private ConstructorInfo ComputeValue(Type attClass)
            {
                return FindAttributeImplCtor(this.pclass.FindImplClass(attClass.AsSubclass(typeof(Lucene.Util.Attribute))));
            }

            public ConstructorInfo this[Type type]
            {
                get
                {
                    return CtorMap.GetOrAdd(type, t => ComputeValue(t));
                }
            }


            private readonly DefaultAttributeFactory pclass;
            public AnonymousClassValue(DefaultAttributeFactory pclass)
            {
                this.pclass = pclass;
            }
        }

        internal DefaultAttributeFactory()
        {
            constructors = new AnonymousClassValue(this);
        }

        public override AttributeImpl CreateAttributeInstance(Type attClass)
        {
            try
            {
                return (AttributeImpl)(constructors[attClass].Invoke(new object[0]));
            }
            catch (Exception e)
            {
                throw;
            }
        }

        private Type FindImplClass(Type attClass)
        {
            try
            {
                return Class.ForName(attClass.GetName() + "Impl", true, attClass.GetClassLoader()).AsSubclass(typeof(AttributeImpl));
            }
            catch (ClassNotFoundException cnfe)
            {
                throw new ArgumentException("Cannot find implementing class for: " + attClass.GetName(), cnfe);
            }
        }
    }

    /// <summary>
    /// <b>Expert</b>: AttributeFactory returning an instance of the given {@code clazz} for the
    /// attributes it implements. For all other attributes it calls the given delegate factory as
    /// fallback. This class can be used to prefer a specific {@code AttributeImpl} which combines
    /// multiple attributes over separate classes.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public abstract class StaticImplementationAttributeFactory<A> : AttributeFactory
        where A: AttributeImpl
    {
        private readonly AttributeFactory @delegate;
        private readonly Type clazz;
        /// <summary>
        /// <b>Expert</b>: Creates an AttributeFactory returning {@code clazz} as instance for the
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
        /// Creates an instance of {@code A}.
        /// </summary>
        protected abstract A CreateInstance();
        public override bool Equals(object other)
        {
            if (this == other)
                return true;
            if (other == null || other.GetType() != this.GetType())
                return false;
            StaticImplementationAttributeFactory<A> af = (StaticImplementationAttributeFactory<A>)(other);
            return this.@delegate.Equals(af.@delegate) && this.clazz == af.clazz;
        }

        public override int GetHashCode()
        {
            return 31 * @delegate.GetHashCode() + clazz.GetHashCode();
        }
    }

    /// <summary>
    /// Returns an AttributeFactory returning an instance of the given {@code clazz} for the attributes
    /// it implements. The given {@code clazz} must have a public no-arg constructor. For all other
    /// attributes it calls the given delegate factory as fallback. This method can be used to prefer a
    /// specific {@code AttributeImpl} which combines multiple attributes over separate classes.
    /// 
    /// <p>Please save instances created by this method in a static final field, because on each call,
    /// this does reflection for creating a {@link MethodHandle}.
    /// </summary>
    public static AttributeFactory GetStaticImplementation<A>(AttributeFactory @delegate, Type clazz)
        where A : AttributeImpl
    {
        ConstructorInfo constr = FindAttributeImplCtor(clazz);
        return new AnonymousStaticImplementationAttributeFactory<A>(@delegate, clazz, constr);
    }

    private sealed class AnonymousStaticImplementationAttributeFactory : StaticImplementationAttributeFactory
    {
        protected A CreateInstance()
        {
            try
            {
                // be explicit with casting, so javac compiles correct call to polymorphic signature:
                AttributeImpl impl = (AttributeImpl)(constr.Invoke(new object[0]));
                // now cast to generic type:
                return (A)(impl);
            }
            catch (Exception e)
            {
                throw;
            }
        }

        private readonly object @delegate;
        private readonly object clazz;
        private readonly MethodHandle constr;
        public AnonymousStaticImplementationAttributeFactory(object @delegate, object clazz, MethodHandle constr) : base(@delegate, clazz)
        {
            this.@delegate = @delegate;
            this.clazz = clazz;
            this.constr = constr;
        }
    }
}