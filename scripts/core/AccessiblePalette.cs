using Godot;

/// <summary>
/// Colours that carry meaning (ally or foe, better or worse, can or can't). With Settings → Gameplay → Colour-blind
/// palette on they switch from red and green, which red-green colour blindness merges, to blue and orange, and a
/// spot you can't target turns grey instead of red. High contrast keeps its own brighter health bar colours.
/// </summary>
public static class AccessiblePalette
{
    public static bool On => GameState.Instance?.ColorblindPalette ?? false;

    public static Color Ally => On ? new Color("4a9be0") : new Color("47b88d");
    public static Color Foe => On ? new Color("ff6f12") : new Color("cf4636");

    /// <summary>A stat that improves after a change.</summary>
    public static Color Better => On ? new Color("9cc8f2") : new Color("bad394");
    /// <summary>A stat that gets worse after a change.</summary>
    public static Color Worse => On ? new Color("f0a75a") : new Color("e2ac91");

    /// <summary>The marker for a spot a spell or troop can't go.</summary>
    public static Color Invalid => On ? new Color("8d9399") : new Color("ff6a58");
    /// <summary>The dragged card's tint over a spot it can't be dropped.</summary>
    public static Color InvalidDrag => On ? new Color(.5f, .52f, .55f, .85f) : new Color(1f, .3f, .24f, .85f);
    /// <summary>The reason a drop won't work, written under the dragged card.</summary>
    public static Color InvalidText => On ? new Color("f0a75a") : new Color("ff8a78");
}
