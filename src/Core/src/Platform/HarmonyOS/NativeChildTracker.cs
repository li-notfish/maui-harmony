using System;
using System.Collections.Generic;

namespace Microsoft.Maui.Platform;

internal sealed class NativeChildTracker<TNode> where TNode : IDisposable
{
	readonly Action<TNode> _addChild;
	readonly Action _removeAllChildren;
	readonly List<TNode> _children = new();

	public NativeChildTracker(Action<TNode> addChild, Action removeAllChildren)
	{
		_addChild = addChild;
		_removeAllChildren = removeAllChildren;
	}

	public TNode Add(TNode child)
	{
		_addChild(child);
		_children.Add(child);
		return child;
	}

	public void Replace(IEnumerable<TNode> children)
	{
		var next = children as IList<TNode> ?? new List<TNode>(children);
		var retained = new HashSet<TNode>(next);
		foreach (var old in _children)
		{
			if (!retained.Contains(old))
				old.Dispose();
		}

		_removeAllChildren();
		_children.Clear();
		foreach (var child in next)
		{
			_addChild(child);
			_children.Add(child);
		}
	}

	public void Clear()
	{
		foreach (var child in _children)
			child.Dispose();
		_removeAllChildren();
		_children.Clear();
	}
}
