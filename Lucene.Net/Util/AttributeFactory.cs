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

namespace Org.Apache.Lucene.Util;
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
    internal static MethodHandle FindAttributeImplCtor(Type clazz)
    {
        try
        {
            return lookup.FindConstructor(clazz, NO_ARG_CTOR).AsType(NO_ARG_RETURNING_ATTRIBUTEIMPL);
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

    private static readonly MethodHandles.Lookup lookup = MethodHandles.PublicLookup();
    private static readonly MethodType NO_ARG_CTOR = MethodType.MethodType(typeof(void));
    private static readonly MethodType NO_ARG_RETURNING_ATTRIBUTEIMPL = MethodType.MethodType(typeof(AttributeImpl));
    /// <summary>
    /// This is the default factory that creates {@link AttributeImpl}s using the class name of the
    /// supplied {@link Attribute} interface class by appending <code>Impl</code> to it.
    /// </summary>
    public static readonly AttributeFactory DEFAULT_ATTRIBUTE_FACTORY = new DefaultAttributeFactory();
    private sealed class DefaultAttributeFactory : AttributeFactory
    {
        private readonly ClassValue<MethodHandle> constructors = new AnonymousClassValue();
        private sealed class AnonymousClassValue : ClassValue<MethodHandle>
        {
            protected MethodHandle ComputeValue(Type attClass)
            {
                return FindAttributeImplCtor(FindImplClass(attClass.AsSubclass(typeof(Org.Apache.Lucene.Util.Attribute))));
            }
        }

        internal DefaultAttributeFactory()
        {
        }

        public override AttributeImpl CreateAttributeInstance(Type attClass)
        {
            try
            {
                return (AttributeImpl)(constructors[attClass].InvokeExact());
            }
            catch (Exception e)
            {
                throw e;
            }
            catch (Exception e)
            {
                throw e;
            }
            catch (Exception e)
            {
                throw new UndeclaredThrowableException(e);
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
            StaticImplementationAttributeFactory af = (StaticImplementationAttributeFactory)(other);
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
        MethodHandle constr = FindAttributeImplCtor(clazz);
        return new AnonymousStaticImplementationAttributeFactory(@delegate, clazz, constr);
    }

    private sealed class AnonymousStaticImplementationAttributeFactory : StaticImplementationAttributeFactory<A>
    {
        protected override A CreateInstance()
        {
            try
            {
                // be explicit with casting, so javac compiles correct call to polymorphic signature:
                AttributeImpl impl = (AttributeImpl)(constr.InvokeExact());
                // now cast to generic type:
                return (A)(impl);
            }
            catch (Exception e)
            {
                throw e;
            }
            catch (Exception e)
            {
                throw e;
            }
            catch (Exception e)
            {
                throw new UndeclaredThrowableException(e);
            }
        }

        private readonly Org.Apache.Lucene.Util.AttributeFactory @delegate;
        private readonly System.Type clazz;
        private readonly MethodHandle constr;
        public AnonymousStaticImplementationAttributeFactory(Org.Apache.Lucene.Util.AttributeFactory @delegate, System.Type clazz, MethodHandle constr) : base(@delegate, clazz)
        {
            this.@delegate = @delegate;
            this.clazz = clazz;
            this.constr = constr;
        }
    }
}