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

public sealed class VirtualMethod<C>
{
    private static readonly HashSet<Method> singletonSet = Collections.SynchronizedSet(new HashSet<Method>());
    private readonly Type baseClass;
    private readonly string method;
    private readonly Type[] parameters;
    private readonly ClassValue<int> distanceOfClass = new AnonymousClassValue(this);
    private sealed class AnonymousClassValue : ClassValue
    {
        protected int ComputeValue(Type subclazz)
        {
            return this.pclass.ReflectImplementationDistance(subclazz);
        }

        private readonly VirtualMethod<C> pclass;
        public AnonymousClassValue(VirtualMethod<C> pclass)
        {
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Creates a new instance for the given {@code baseClass} and method declaration.
    /// </summary>
    /// <exception cref = "UnsupportedOperationException">if you create a second instance of the same {@code
    ///     baseClass} and method declaration combination. This enforces the singleton status.</exception>
    /// <exception cref = "IllegalArgumentException">if {@code baseClass} does not declare the given method.</exception>
    public VirtualMethod(Type baseClass, string method, params Type[] parameters)
    {
        this.baseClass = baseClass;
        this.method = method;
        this.parameters = parameters;
        try
        {
            if (!singletonSet.Add(baseClass.GetDeclaredMethod(method, parameters)))
                throw new NotSupportedException("VirtualMethod instances must be singletons and therefore " + "assigned to static final members in the same class, they use as baseClass ctor param.");
        }
        catch (NoSuchMethodException nsme)
        {
            throw new ArgumentException(baseClass.GetName() + " has no such method: " + nsme.GetMessage());
        }
        distanceOfClass = new AnonymousClassValue(this);
    }

    /// <summary>
    /// Returns the distance from the {@code baseClass} in which this method is overridden/implemented
    /// in the inheritance path between {@code baseClass} and the given subclass {@code subclazz}.
    /// </summary>
    /// <returns>0 iff not overridden, else the distance to the base class</returns>
    public int GetImplementationDistance(Type subclazz)
    {
        return distanceOfClass[subclazz].IntValue();
    }

    /// <summary>
    /// Returns, if this method is overridden/implemented in the inheritance path between {@code
    /// baseClass} and the given subclass {@code subclazz}.
    ///
    /// <p>You can use this method to detect if a method that should normally be final was overridden
    /// by the given instance's class.
    /// </summary>
    /// <returns>{@code false} iff not overridden</returns>
    public bool IsOverriddenAsOf(Type subclazz)
    {
        return GetImplementationDistance(subclazz) > 0;
    }

    internal int ReflectImplementationDistance(Type subclazz)
    {
        if (!baseClass.IsAssignableFrom(subclazz))
            throw new ArgumentException(subclazz.GetName() + " is not a subclass of " + baseClass.GetName());
        bool overridden = false;
        int distance = 0;
        for (Type clazz = subclazz; clazz != baseClass && clazz != null; clazz = clazz.GetSuperclass())
        {
            // lookup method, if success mark as overridden
            if (!overridden)
            {
                try
                {
                    clazz.GetDeclaredMethod(method, parameters);
                    overridden = true;
                }
                catch (NoSuchMethodException _)
                {
                }
            }

            // increment distance if overridden
            if (overridden)
                distance++;
        }

        return distance;
    }

    /// <summary>
    /// Utility method that compares the implementation/override distance of two methods.
    /// </summary>
    /// <returns>
    ///     <ul>
    ///       <li>&gt; 1, iff {@code m1} is overridden/implemented in a subclass of the class
    ///           overriding/declaring {@code m2}
    ///       <li>&lt; 1, iff {@code m2} is overridden in a subclass of the class overriding/declaring
    ///           {@code m1}
    ///       <li>0, iff both methods are overridden in the same class (or are not overridden at all)
    ///     </ul></returns>
    public static int CompareImplementationDistance<C>(Type clazz, VirtualMethod<C> m1, VirtualMethod<C> m2)
    {
        return m1.GetImplementationDistance(clazz).CompareTo(m2.GetImplementationDistance(clazz));
    }
}
