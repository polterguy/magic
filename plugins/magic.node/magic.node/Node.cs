/*
 * Magic Cloud, copyright (c) 2023 AINIRO.IO, Ltd. See the attached LICENSE file for details. For license inquiries you can send an email to team@ainiro.io
 */

using System;
using System.Linq;
using System.Collections.Generic;

namespace magic.node
{
    /// <summary>
    /// Graph class allowing you to declare tree structures as name/value/children collections.
    /// Note, contrary to JSON, and similar formats, the name is not a "key", and can be duplicated
    /// multiple times in the same "scope". In addition, each node can have both a value and children.
    /// </summary>
    public class Node : ICloneable
    {
        /*
         * Created when it is first needed, since most nodes, the ones holding a value, never have any children.
         */
        List<Node> _children;
        string _name;

        /// <summary>
        /// Creates an empty node, with a "" name, a null value, and zero children.
        /// </summary>
        public Node()
        {
            Name = "";
        }

        /// <summary>
        /// Creates a new node with the specified name, null value, and zero children.
        /// </summary>
        /// <param name="name">Name for node.</param>
        public Node(string name)
        {
            Name = name;
        }

        /// <summary>
        /// Creates a new node with the given name, given value, and zero children.
        /// </summary>
        /// <param name="name">Name for node.</param>
        /// <param name="value">Value for node.</param>
        public Node(string name, object value)
        {
            Name = name;
            Value = value;
        }

        /// <summary>
        /// Creates a new node with the given name, value and children.
        ///
        /// Notice, the initial children will be untied from the current
        /// parent, if any.
        /// </summary>
        /// <param name="name">Name for node.</param>
        /// <param name="value">Value for node.</param>
        /// <param name="children">Initial children collection for node.</param>
        public Node(string name, object value, IEnumerable<Node> children)
        {
            Name = name;
            Value = value;
            _children = new List<Node>(children);
            foreach (var idx in _children)
            {
                idx.Parent = this;
            }
        }

        /// <summary>
        /// Name of your node.
        /// </summary>
        public string Name
        {
            get { return _name; }
            set { _name = value ?? throw new ArgumentNullException(nameof(value)); }
        }

        /// <summary>
        /// Value of your node.
        /// </summary>
        public object Value { get; set; }

        /// <summary>
        /// Your node's children.
        /// </summary>
        public IEnumerable<Node> Children
        {
            get { return _children ??= new List<Node>(); }
        }

        /// <summary>
        /// Number of children of your node, without having to enumerate them.
        /// </summary>
        public int ChildCount
        {
            get { return _children?.Count ?? 0; }
        }

        /// <summary>
        /// Returns the child at the specified index, without having to enumerate the children.
        /// </summary>
        /// <param name="index">Zero based index of the child to return.</param>
        /// <returns>The child at the specified index.</returns>
        public Node ChildAt(int index)
        {
            if (_children == null)
                throw new ArgumentOutOfRangeException(nameof(index));
            return _children[index];
        }

        /// <summary>
        /// Returns the zero based index of the specified child, or -1 if it is not a child of this node.
        /// </summary>
        /// <param name="child">Child to find the index of.</param>
        /// <returns>The index of the specified child, or -1.</returns>
        public int IndexOf(Node child)
        {
            return _children?.IndexOf(child) ?? -1;
        }

        /// <summary>
        /// Your node's parent node, if any.
        ///
        /// Will be null if the node has no parents and is a root node.
        /// </summary>
        public Node Parent { get; private set; }

        /// <summary>
        /// Returns the "elder sibling" for your node, if any.
        /// </summary>
        public Node Previous
        {
            get
            {
                // Node has no "next sibling" node unless it has a parent node.
                if (Parent == null)
                    return null;

                var indexOfThis = Parent._children.IndexOf(this);
                if (indexOfThis == 0)
                    return null; // No more "younger siblings".

                return Parent._children[indexOfThis - 1];
            }
        }

        /// <summary>
        /// Returns the "younger sibling" for your node, if any.
        /// </summary>
        public Node Next
        {
            get
            {
                // Node has no "next sibling" node unless it has a parent node.
                if (Parent == null)
                    return null;

                var indexOfThis = Parent._children.IndexOf(this);
                if (indexOfThis == Parent._children.Count - 1)
                    return null; // No more "elder siblings".

                return Parent._children[indexOfThis + 1];
            }
        }

        /// <summary>
        /// Returns the nearest node with the specified name, looking at your elder siblings first, nearest first, then your
        /// parent, then your parent's elder siblings, and so on upwards, or null if there is none.
        ///
        /// Notice, a single pass, as opposed to repeatedly using Previous, which has to find its own position
        /// amongst its siblings every time.
        /// </summary>
        /// <param name="name">Name of node to look for.</param>
        /// <returns>The nearest node with the specified name, or null.</returns>
        public Node FindElderOrAncestor(string name)
        {
            var node = this;
            while (node.Parent != null)
            {
                var siblings = node.Parent._children;
                for (var idx = siblings.IndexOf(node) - 1; idx >= 0; idx--)
                {
                    if (siblings[idx].Name == name)
                        return siblings[idx];
                }
                node = node.Parent;
                if (node.Name == name)
                    return node;
            }
            return null;
        }

        /// <summary>
        /// Appends a node into the node's children collection.
        /// </summary>
        /// <param name="value">Node to append. Notice, will be untied from any previous parents.</param>
        public void Add(Node value)
        {
            // Removing from its original parent.
            value.Parent?.Remove(value);

            value.Parent = this;
            (_children ??= new List<Node>()).Add(value);
        }

        /// <summary>
        /// Inserts the node at the specified index in its children collection.
        /// </summary>
        /// <param name="index">Where to insert the node.</param>
        /// <param name="value">Node to insert. Notice, will be untied from any previous parents.</param>
        public void Insert(int index, Node value)
        {
            // Removing from its original parent.
            value.Parent?.Remove(value);

            value.Parent = this;
            (_children ??= new List<Node>()).Insert(index, value);
        }

        /// <summary>
        /// Inserts the node before the node's current position in its parent's children collection.
        /// </summary>
        /// <param name="value">Node to insert. Notice, will be untied from any previous parents.</param>
        public void InsertBefore(Node value)
        {
            if (Parent == null)
                throw new ArgumentException("Cannot insert before since current node is a root node");

            // Removing from its original parent.
            value.Parent?.Remove(value);

            var indexOfThis = Parent._children.IndexOf(this);
            Parent.Insert(indexOfThis, value);
        }

        /// <summary>
        /// Inserts the node after the node's current position in its parent's children collection.
        /// </summary>
        /// <param name="value">Node to insert. Notice, will be untied from any previous parents.</param>
        public void InsertAfter(Node value)
        {
            if (Parent == null)
                throw new ArgumentException("Cannot insert after since current node is a root node");

            // Removing from its original parent.
            value.Parent?.Remove(value);

            var indexOfThis = Parent._children.IndexOf(this);
            Parent.Insert(indexOfThis + 1, value);
        }

        /// <summary>
        /// Appends a range of nodes to the node's children collection.
        /// </summary>
        /// <param name="values">Nodes to append. Notice, all nodes will be untied from any previous parents.</param>
        public void AddRange(IEnumerable<Node> values)
        {
            // ToList in case caller supplies for instance a Children collection to another node, which would
            // invalidate the enumerator during untie operation.
            foreach (var idx in values.ToList())
            {
                Add(idx);
            }
        }

        /// <summary>
        /// Moves all children of the specified node to the end of this node's children collection, keeping their order,
        /// leaving the specified node without children.
        ///
        /// Equivalent to AddRange(source.Children), except it is linear in the number of children, since AddRange
        /// untied one child at a time, which shifted the remaining children of the source for each of them.
        /// </summary>
        /// <param name="source">Node to move all children from. Must not be this node.</param>
        public void MoveChildrenFrom(Node source)
        {
            if (ReferenceEquals(source, this))
                return; // Moving every child to the end of its own collection changes nothing.

            var moving = source._children;
            if (moving == null || moving.Count == 0)
                return;
            foreach (var idx in moving)
            {
                idx.Parent = this;
            }
            (_children ??= new List<Node>(moving.Count)).AddRange(moving);
            moving.Clear();
        }

        /// <summary>
        /// Removes the specified node from the node's children collection.
        /// </summary>
        /// <param name="value">Removes the specified node from the Children collection of the current node.</param>
        public void Remove(Node value)
        {
            if (_children != null && _children.Remove(value))
                value.Parent = null;
            else
                throw new ArgumentException("Node does not belong to current node's children collection.");
        }

        /// <summary>
        /// Removes the specified nodes from the node's children collection.
        ///
        /// Equivalent to invoking Remove once for each node, except it is a single pass through the children, since
        /// removing one child at a time shifts the remaining children for each of them.
        /// </summary>
        /// <param name="values">Nodes to remove. Nodes that are not children of the current node are ignored.</param>
        public void RemoveRange(IEnumerable<Node> values)
        {
            var removing = values.ToHashSet();
            _children?.RemoveAll(x =>
            {
                if (!removing.Contains(x))
                    return false;
                x.Parent = null;
                return true;
            });
        }

        /// <summary>
        /// Removes all nodes from the node's children collection.
        /// </summary>
        public void Clear()
        {
            if (_children == null)
                return;

            // Making sure we reset nodes' parents properties first.
            foreach (var idx in _children)
            {
                idx.Parent = null;
            }
            _children.Clear();
        }

        /// <summary>
        /// Clones the given node, except its parent or ancestor node(s),
        /// and returns the result.
        /// </summary>
        /// <returns>A clone of the current node. Notice, values are also cloned,
        /// but only if they implement ICloneable.</returns>
        public Node Clone()
        {
            return Clone(0);
        }

        /*
         * Upper bound on nesting depth while cloning, guarding against an uncatchable stack
         * overflow - which would terminate the whole process - from a maliciously deep node tree.
         * The limit is far above the 256 the serializers accept and any realistic lambda, so it
         * never rejects a tree that normal operation would build or parse.
         */
        const int MaxCloneDepth = 1024;

        Node Clone(int depth)
        {
            if (depth > MaxCloneDepth)
                throw new InvalidOperationException("Node is nested too deeply to clone");

            var value = Value;
            if (value is Node nodeValue)
                value = nodeValue.Clone(depth + 1); // A node held as a value is cloned under the same depth budget, so a node that is its own value cannot recurse forever.
            else if (value is ICloneable cloner)
                value = cloner.Clone();

            var result = new Node(Name, value);
            var count = ChildCount;
            if (count > 0)
            {
                result._children = new List<Node>(count);
                for (var idx = 0; idx < count; idx++)
                {
                    var clone = _children[idx].Clone(depth + 1);
                    clone.Parent = result;
                    result._children.Add(clone);
                }
            }
            return result;
        }

        /// <summary>
        /// Removes the node from its parent's children collection.
        /// </summary>
        public void UnTie()
        {
            Parent._children.Remove(this);
            Parent = null;
        }

        /// <summary>
        /// Sorts the node given the specified functor.
        /// </summary>
        /// <param name="functor">Comparison functor</param>
        public void Sort(Comparison<Node> functor)
        {
            _children?.Sort(functor);
        }

        /// <summary>
        /// Removes all nodes except the first max number of nodes.
        /// </summary>
        /// <param name="max">Maximum number of nodes to keep</param>
        public void Max(int max)
        {
            if (_children != null && _children.Count > max)
                _children.RemoveRange(max, _children.Count - max);
        }

        #region [ -- Interface implementation -- ]

        object ICloneable.Clone()
        {
            return Clone();
        }

        #endregion
    }
}
