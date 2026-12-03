using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using PixelBot.Presentation.Theme;

namespace PixelBot.Presentation.Controls;

/// <summary>
/// Card pixel-art 3D stile Coloring Pixels con cornice ink 2px e smusso interno.
/// </summary>
internal sealed class ModCardPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float CornerRadius { get; set; } = 0f;

    public ModCardPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        BackColor = ModTheme.Surface;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var parentBrush = new SolidBrush(Parent?.BackColor ?? ModTheme.Base);
        e.Graphics.FillRectangle(parentBrush, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        ModTheme.DrawPixelBevelBox(
            e.Graphics,
            ClientRectangle,
            ModTheme.Surface,
            ModTheme.BevelLight,
            ModTheme.BevelShadow,
            shadowDepth: ModTheme.CurrentStyle == UiVisualStyle.Voxel3D ? 3 : 2);

        if (ModTheme.CurrentStyle == UiVisualStyle.WoolLoop)
            ModTheme.DrawWoolCornerPins(e.Graphics, ClientRectangle);
    }
}
