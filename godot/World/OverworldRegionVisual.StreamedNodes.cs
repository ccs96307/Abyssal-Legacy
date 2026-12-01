using Godot;
using System.Collections.Generic;

namespace AbyssalLegacy;

public partial class OverworldRegionVisual
{
    private readonly List<Node2D> _streamedDepthNodes = new();

    private void AddStreamedDepthNode(Node2D node)
    {
        DepthLayer.AddChild(node);
        _streamedDepthNodes.Add(node);
    }

    private void AttachStreamedDepthNodes(Node2D worldYSortRoot)
    {
        foreach (var node in _streamedDepthNodes)
            if (GodotObject.IsInstanceValid(node) && node.GetParent() == DepthLayer)
                node.Reparent(worldYSortRoot, keepGlobalTransform: true);
    }

    private void DetachStreamedDepthNodes(Node2D worldYSortRoot)
    {
        foreach (var node in _streamedDepthNodes)
            if (GodotObject.IsInstanceValid(node) && node.GetParent() == worldYSortRoot)
                node.Reparent(DepthLayer, keepGlobalTransform: true);
    }

    private void FreeStreamedDepthNodes(Node2D worldYSortRoot)
    {
        foreach (var node in _streamedDepthNodes)
            if (GodotObject.IsInstanceValid(node) && node.GetParent() == worldYSortRoot)
                node.QueueFree();
        _streamedDepthNodes.Clear();
    }
}
