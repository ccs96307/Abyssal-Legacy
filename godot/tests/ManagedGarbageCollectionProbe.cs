using System;
using Godot;

namespace AbyssalLegacy.Tests;

[GlobalClass]
public partial class ManagedGarbageCollectionProbe : Node
{
    public void CollectAndWaitForFinalizers()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
