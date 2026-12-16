using System.Collections.Generic;
using Godot;

/// <summary>Reflow newly rebuilt activity rows without changing game actions.</summary>
public partial class ModalActivityLayout : Node
{
    public Control Body;
    private readonly HashSet<ulong> _dressed = new();
    private double _elapsed;
    public override void _Process(double delta)
    {
        _elapsed += delta; if (_elapsed < .2 || Body == null) return; _elapsed = 0;
        Visit(Body);
    }
    private void Visit(Node node)
    {
        if (node is BaseButton) { if (_dressed.Add(node.GetInstanceId())) ModalUi.Dress(node); return; } // Button's own icon/text group must not wrap.
        if (_dressed.Add(node.GetInstanceId()) && node is Control control)
        {
            RealmModal.RelaxMinimums(control);
            ModalUi.Dress(control);
        }
        // By index, not GetChildren(): this walks the whole page five times a second, and a Godot array left to the
        // garbage collector is freed on .NET's finalizer thread, which can race the engine and crash it.
        for (var i = 0; i < node.GetChildCount(); i++) Visit(node.GetChild(i));
    }
}
