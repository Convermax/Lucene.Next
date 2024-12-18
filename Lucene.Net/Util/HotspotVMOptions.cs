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
internal sealed class HotspotVMOptions
{
    // can't construct
    private HotspotVMOptions()
    {
    }

    /// <summary>
    /// True iff the Java VM is based on Hotspot and has the Hotspot MX bean readable by Lucene
    /// </summary>
    public static readonly bool IS_HOTSPOT_VM;
    /// <summary>
    /// Returns an optional with the value of a Hotspot VM option. If the VM option does not exist or
    /// is not readable, returns an empty optional.
    /// </summary>
    public static Optional<string> Get(string name)
    {
        return ACCESSOR.Apply(Objects.RequireNonNull(name, "name"));
    }

    //private static readonly string MANAGEMENT_FACTORY_CLASS = "java.lang.management.ManagementFactory";
    //private static readonly string HOTSPOT_BEAN_CLASS = "com.sun.management.HotSpotDiagnosticMXBean";
    private static readonly Func<string, Optional<string>> ACCESSOR;
    static HotspotVMOptions()
    {
        bool isHotspot = false;
        Func<string, Optional<string>> accessor = ((name) => Optional<string>.Empty());
        //try
        //{
        //    Type beanClazz = Class.ForName(HOTSPOT_BEAN_CLASS);
        // we use reflection for this, because the management factory is not part
        //    // of java.base module:
        //    object hotSpotBean = Class.ForName(MANAGEMENT_FACTORY_CLASS).GetMethod("getPlatformMXBean", typeof(Type)).Invoke(null, new object[] { beanClazz });
        //    if (hotSpotBean != null)
        //    {
        //        MethodInfo getVMOptionMethod = beanClazz.GetMethod("getVMOption", typeof(string));
        //        MethodInfo getValueMethod = getVMOptionMethod.ReturnType.GetMethod("getValue");
        //        isHotspot = true;
        //        accessor = ((name) =>
        //        {
        //            try
        //            {
        //                object vmOption = getVMOptionMethod.Invoke(hotSpotBean,new object[] { name });
        //                return Optional<string>.Of(getValueMethod.Invoke(vmOption , new object[0]).ToString());
        //            }
        //            catch (ReflectiveOperationException e)
        //            {
        //                return Optional<string>.Empty();
        //            }
        //            catch (Exception e)
        //            {
        //                return Optional<string>.Empty();
        //            }
        //        });
        //    }
        //}
        //catch (ReflectiveOperationException e)
        //{
        //    isHotspot = false;
        //    Logger log = Logger.GetLogger(typeof(HotspotVMOptions).GetName());
        //    System.Module module = typeof(HotspotVMOptions).GetModule();
        //    ModuleLayer layer = module.GetLayer();
        //    // classpath / unnamed module has no layer, so we need to check:
        //    if (layer != null && layer.FindModule("jdk.management").Map(module.CanRead).OrElse(false) == false)
        //    {
        //        log.Warning("Lucene cannot access JVM internals to optimize algorithms or calculate object sizes, unless the 'jdk.management' Java module " + "is readable [please add 'jdk.management' to modular application either by command line or its module descriptor].");
        //    }
        //    else
        //    {
        //        log.Warning("Lucene cannot optimize algorithms or calculate object sizes for JVMs that are not based on Hotspot or a compatible implementation.");
        //    }
        //}
        //catch (Exception e)
        //{
        //    isHotspot = false;
        //    Logger log = Logger.GetLogger(typeof(HotspotVMOptions).GetName());
        //    System.Module module = typeof(HotspotVMOptions).GetModule();
        //    ModuleLayer layer = module.GetLayer();
        //    // classpath / unnamed module has no layer, so we need to check:
        //    if (layer != null && layer.FindModule("jdk.management").Map(module.CanRead).OrElse(false) == false)
        //    {
        //        log.Warning("Lucene cannot access JVM internals to optimize algorithms or calculate object sizes, unless the 'jdk.management' Java module " + "is readable [please add 'jdk.management' to modular application either by command line or its module descriptor].");
        //    }
        //    else
        //    {
        //        log.Warning("Lucene cannot optimize algorithms or calculate object sizes for JVMs that are not based on Hotspot or a compatible implementation.");
        //    }
        //}

        IS_HOTSPOT_VM = isHotspot;
        ACCESSOR = accessor;
    }
}