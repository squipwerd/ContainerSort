using System;

namespace ContainerSort;

/// <summary>
/// Places the button on the title's row, right of the text. The slots grow downwards from the middle of the screen
/// and the Done button moves with them; on very wide screens the game's own Done button ends up over the hotbar.
/// The title row stays clear at every screen shape. All values are canvas units from the middle of the screen.
/// </summary>
public static class ButtonLayout
{
    public const float Gap = 10f;
    public const float RowHeight = 60f;

    /// <param name="halfText">Half the width of the title, subtitle or their backdrop, whichever is widest.</param>
    /// <param name="halfButton">Half the width of the button, including its backdrop.</param>
    public static (float X, float Y) Place(float halfText, float titleY, float halfButton, float halfCanvas)
    {
        var x = halfText + Gap + halfButton;
        // A title too long to leave room beside it: sit above it instead.
        return x + halfButton + Gap <= halfCanvas ? (x, titleY) : (0f, titleY + RowHeight);
    }
}
