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

namespace Lucene.Util;

/// <summary>
/// <para>
/// A utility for keeping backwards compatibility on previously abstract methods (or similar
/// replacements).
/// </para>
/// <para>
/// Before the replacement method can be made abstract, the old method must kept deprecated. If
/// somebody still overrides the deprecated method in a non-final class, you must keep track, of this
/// and maybe delegate to the old method in the subclass. The cost of reflection is minimized by the
/// following usage of this class:
/// </para>
/// <para>
/// Define <b>static final</b> fields in the base class (<c>BaseClass</c>), where the
/// old and new method are declared:
/// </para>
/// <code>
///  static final VirtualMethod&lt;BaseClass&gt; newMethod =
///   new VirtualMethod&lt;BaseClass&gt;(BaseClass.class, "newName", parameters...);
///  static final VirtualMethod&lt;BaseClass&gt; oldMethod =
///   new VirtualMethod&lt;BaseClass&gt;(BaseClass.class, "oldName", parameters...);
/// </code>
/// <para>
/// This enforces the singleton status of these objects, as the maintenance of the cache would be
/// too costly else. If you try to create a second instance of for the same method/<c>baseClass</c>
/// combination, an exception is thrown.
/// </para>
/// <para>
/// To detect if e.g. the old method was overridden by a more far subclass on the inheritance path
/// to the current instance's class, use a <b>non-static</b> field:
/// </para>
/// <code>
///  final boolean isDeprecatedMethodOverridden =
///   AccessController.doPrivileged((PrivilegedAction&lt;Boolean&gt;) () -&gt;
///    (oldMethod.getImplementationDistance(this.getClass()) &gt; newMethod.getImplementationDistance(this.getClass())));
///
///  &lt;em&gt;// alternatively (more readable):&lt;/em&gt;
///  final boolean isDeprecatedMethodOverridden =
///   AccessController.doPrivileged((PrivilegedAction&lt;Boolean&gt;) () -&gt;
///    VirtualMethod.compareImplementationDistance(this.getClass(), oldMethod, newMethod) &gt; 0);
/// </code>
/// <para>
/// <c>GetImplementationDistance</c> returns the distance of the subclass that overrides this
/// method. The one with the larger distance should be used preferable. This way also more
/// complicated method rename scenarios can be handled (think of 2.9 <c>TokenStream</c>
/// deprecations).
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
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
    /// Creates a new instance for the given <c>baseClass</c> and method declaration.
    /// </summary>
    /// <exception cref="NotSupportedException">if you create a second instance of the same <c>baseClass</c> and method declaration combination. This enforces the singleton status.</exception>
    /// <exception cref="ArgumentException">if <c>baseClass</c> does not declare the given method.</exception>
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
    /// Returns the distance from the <c>baseClass</c> in which this method is overridden/implemented
    /// in the inheritance path between <c>baseClass</c> and the given subclass <c>subclazz</c>.
    /// </summary>
    /// <returns>0 iff not overridden, else the distance to the base class</returns>
    public int GetImplementationDistance(Type subclazz)
    {
        return distanceOfClass[subclazz].IntValue();
    }

    /// <summary>
    /// <para>
    /// Returns, if this method is overridden/implemented in the inheritance path between <c>baseClass</c> and the given subclass <c>subclazz</c>.
    /// </para>
    /// <para>
    /// You can use this method to detect if a method that should normally be final was overridden
    /// by the given instance's class.
    /// </para>
    /// </summary>
    /// <returns><c>false</c> iff not overridden</returns>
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
                catch (NoSuchMethodException)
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
    /// <returns><list type="bullet">
    /// <item><description>&gt; 1, iff <c>m1</c> is overridden/implemented in a subclass of the class
    ///           overriding/declaring <c>m2</c></description></item>
    /// <item><description>&lt; 1, iff <c>m2</c> is overridden in a subclass of the class overriding/declaring
    ///           <c>m1</c></description></item>
    /// <item><description>0, iff both methods are overridden in the same class (or are not overridden at all)</description></item>
    /// </list></returns>
    public static int CompareImplementationDistance<C>(Type clazz, VirtualMethod<C> m1, VirtualMethod<C> m2)
    {
        return m1.GetImplementationDistance(clazz).CompareTo(m2.GetImplementationDistance(clazz));
    }
}
