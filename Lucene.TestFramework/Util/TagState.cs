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
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
[ExtendWith(typeof(TagStateAttribute.Condition))]
public class TagStateAttribute : System.Attribute
{
    public bool enabled { get; private init; }
    public string sysProperty { get; private init; }

    /// <summary>
    /// Execution condition to ignore a tagged test depending on the tag's system property state.
    /// </summary>
    internal sealed class Condition : ExecutionCondition
    {
        public ConditionEvaluationResult EvaluateExecutionCondition(ExtensionContext context)
        {
            var opt = context.GetElement();
            if (opt.IsPresent())
            {
                var element = opt.Get();
                    var stateAnn_ = AnnotationSupport.FindAnnotation<TagStateAttribute>(element, typeof(TagStateAttribute));
                    if (stateAnn_.IsPresent())
                    {
                        var stateAnn = stateAnn_.Get();
                        var tagAnns = AnnotationSupport.FindRepeatableAnnotations(element, typeof(Tag));
                        if (tagAnns.Count != 1)
                        {
                            throw new Exception("Expected exactly one @Tag meta-annotation on: " + element);
                        }

                        string tag = tagAnns[0].Value();
                        var enabled = context.GetConfigurationParameter(stateAnn.sysProperty, bool.Parse).OrElse(stateAnn.enabled);
                        return enabled ? ConditionEvaluationResult.Enabled("@" + tag + " enabled") : ConditionEvaluationResult.Disabled("@" + tag + " disabled; use -D" + stateAnn.sysProperty + "=true to enable.");
                    }
            }

            return ConditionEvaluationResult.Enabled("no @TestGroupTag found");
        }
    }

    public TagStateAttribute(bool enabled, string sysProperty)
    {
        this.enabled = enabled;
        this.sysProperty = sysProperty;
    }
}
