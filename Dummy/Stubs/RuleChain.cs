
using System.Data;
using System.Diagnostics;

namespace System;
public class RuleChain:TestRule
{
    private Queue<object> chain = new Queue<object>();

    public RuleChain(TestRule rule)
    {
        chain.Enqueue(rule);
    }

    public RuleChain(TestRuleAdapter rule)
    {
        chain.Enqueue(rule);
    }

    public static RuleChain OuterRule(TestRule rule)
    {
        return new RuleChain(rule);
    }
    public static RuleChain OuterRule(TestRuleAdapter rule)
    {
        return new RuleChain(rule);
    }

    public override Statement Apply(Statement s, Description d)
    {
        return s;
    }

    public RuleChain Around(TestRule rule)
    {
        //var stackTrace = new StackTrace().GetFrames().TakeWhile(t=> t.GetMethod() is MethodInfo mi ? !mi.DeclaringType.FullName.Contains("Xunit"): true).Last().t.GetMethod().DeclaringType;
        rule.Apply(new Statement(), new Description()).Evaluate();
        chain.Enqueue(rule);
        return this;
    }
    public RuleChain Around(TestRuleAdapter rule)
    {
        chain.Enqueue(rule);
        return this;
    }
}