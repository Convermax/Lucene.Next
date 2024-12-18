
using System.Data;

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


    public RuleChain Around(TestRule rule)
    {
        chain.Enqueue(rule);
        return this;
    }
    public RuleChain Around(TestRuleAdapter rule)
    {
        chain.Enqueue(rule);
        return this;
    }
}