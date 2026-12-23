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

namespace Lucene.Tests.Util;
public class TestRuleRestoreSystemProperties : TestRuleAdapter
{
    private readonly string[] propertyNames;
    private readonly Dictionary<string, string> restore = new Dictionary<string, string>();
    public TestRuleRestoreSystemProperties(params string[] propertyNames)
    {
        this.propertyNames = propertyNames;
        if (propertyNames.Length == 0)
        {
            throw new ArgumentException("No properties to restore? Odd.");
        }
    }

    protected override void Before()
    {
        base.Before();
        if (Asserts.Enabled && !(restore.IsEmpty()))
            throw new InvalidOperationException("restore.IsEmpty()");
        foreach (string key in propertyNames)
        {
            restore.Put(key, DummySystem.GetProperty(key));
        }
    }

    protected override void AfterAlways(IList<Exception> errors)
    {
        foreach (string key in propertyNames)
        {
            try
            {
                restore.TryGetValue(key, out string? value);
                if (value == null)
                {
                    DummySystem.ClearProperty(key);
                }
                else
                {
                    DummySystem.SetProperty(key, value);
                }
            }
            catch (SecurityException e)
            {
                // We should have permission to write but if we don't, record the error
                errors.Add(e);
            }
        }

        restore.Clear();
        base.AfterAlways(errors);
    }
}