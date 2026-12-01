using UnityEngine;
using System;

// Behaviour tree
// Each node returns Success, Failure or Running

public enum NodeState
{
    Success,
    Failure,
    Running
}

public abstract class Node
{
    public string Name { get; }

    public NodeState LastState { get; private set; }

    protected Node(string name)
    {
        Name = name;
    }

    public NodeState Tick()
    {
        LastState = Evaluate();
        return LastState;
    }

    protected abstract NodeState Evaluate();
}

public class Selector : Node
{
    readonly Node[] children;

    public Selector(string name, params Node[] children) : base(name)
    {
        this.children = children;
    }

    protected override NodeState Evaluate()
    {
        foreach (Node child in children)
        {
            NodeState state = child.Tick();
            if (state != NodeState.Failure) return state;
        }
        return NodeState.Failure;
    }
}

public class Sequence : Node
{
    readonly Node[] children;

    public Sequence(string name, params Node[] children) : base(name)
    {
        this.children = children;
    }

    protected override NodeState Evaluate()
    {
        foreach (Node child in children)
        {
            NodeState state = child.Tick();
            if (state != NodeState.Success) return state;
        }
        return NodeState.Success;
    }
}

// checks if cooldown is ready
public class ConditionNode: Node
{
    readonly Func<bool> check;

    public ConditionNode(string name, Func<bool> check) : base(name)
    {
        this.check = check;
    }

    protected override NodeState Evaluate()
    {
        return check() ? NodeState.Success : NodeState.Failure;
    }
}

// action = does something
public class ActionNode : Node
{
    readonly Func<NodeState> action;

    public ActionNode(string name, Func<NodeState> action) : base(name)
    {
        this.action = action;
    }

    protected override NodeState Evaluate()
    { 
        return action();
    }
}
