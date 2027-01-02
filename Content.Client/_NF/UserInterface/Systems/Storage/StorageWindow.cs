using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.UserInterface.Systems.Storage.Controls;

/// <summary>
/// This is Content workaround for the bug introduced on RT by "Make windows keep relative position when game re-sizes" commit
/// (see https://github.com/space-wizards/RobustToolbox/issues/7148).
/// Basically we overload EnteredTree()/ExitedTree to force the parent to rearrange Controls after resizing.
/// This should be deleted once this has been fixed in the engine.
/// </summary>

public sealed partial class StorageWindow
{
    private Control? _storageTrackedParent;

    protected override void EnteredTree()
    {
        base.EnteredTree();

        if (Parent == null)
            return;

        _storageTrackedParent = Parent;
        _storageTrackedParent.OnResized += OnStorageParentResized;
    }

    protected override void ExitedTree()
    {
        if (_storageTrackedParent != null)
            _storageTrackedParent.OnResized -= OnStorageParentResized;

        _storageTrackedParent = null;
        base.ExitedTree();
    }

    private void OnStorageParentResized()
    {
        if (Parent is LayoutContainer) //LayoutContainer is properly taking care of Controls placement on Resize
            return;

        if (_storageTrackedParent == null || Parent != _storageTrackedParent)
            return;

        InvalidateArrange();
        Parent.InvalidateArrange();
    }
}
