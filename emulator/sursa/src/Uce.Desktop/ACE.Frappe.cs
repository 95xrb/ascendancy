using System.Runtime.InteropServices;

namespace Uce;

internal static class Frappe
{
    // https://catppuccin.com/palette/#frappé
    internal static readonly Color Crust = Color.FromArgb(35, 38, 52);
    internal static readonly Color Mantle = Color.FromArgb(41, 44, 60);
    internal static readonly Color Base = Color.FromArgb(48, 52, 70);
    internal static readonly Color Surface = Color.FromArgb(65, 69, 89);
    internal static readonly Color Surface1 = Color.FromArgb(81, 87, 109);
    internal static readonly Color Overlay = Color.FromArgb(131, 139, 167);
    internal static readonly Color Text = Color.FromArgb(198, 208, 245);
    internal static readonly Color Muted = Color.FromArgb(165, 173, 206);
    internal static readonly Color Blue = Color.FromArgb(140, 170, 238);
    internal static readonly Color Lavender = Color.FromArgb(186, 187, 241);
    internal static readonly Color Mauve = Color.FromArgb(202, 158, 230);
    internal static readonly Color Teal = Color.FromArgb(129, 200, 190);
    internal static readonly Color Peach = Color.FromArgb(239, 159, 118);

    internal static void StyleCombo(ComboBox combo)
    {
        combo.BackColor = Surface;
        combo.ForeColor = Text;
        combo.FlatStyle = FlatStyle.Flat;
        combo.DrawMode = DrawMode.OwnerDrawFixed;
        combo.DropDownStyle = ComboBoxStyle.DropDownList;
        combo.ItemHeight = 26;
        combo.DrawItem += (_, e) =>
        {
            var selected = (e.State & DrawItemState.Selected) != 0;
            using var fill = new SolidBrush(selected ? Surface1 : Surface);
            e.Graphics.FillRectangle(fill, e.Bounds);
            if (e.Index < 0)
                return;
            var bounds = Rectangle.Inflate(e.Bounds, -7, 0);
            TextRenderer.DrawText(e.Graphics, combo.GetItemText(combo.Items[e.Index]), combo.Font, bounds, Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        };
    }

    internal static void StyleCaption(nint handle)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
            return;
        var backdrop = ColorTranslator.ToWin32(Crust);
        var text = ColorTranslator.ToWin32(Text);
        _ = DwmSetWindowAttribute(handle, 35, in backdrop, sizeof(int));
        _ = DwmSetWindowAttribute(handle, 36, in text, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);

    internal sealed class MenuRenderer : ToolStripProfessionalRenderer
    {
        internal MenuRenderer() : base(new MenuColors()) => RoundedEdges = false;

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Text : Overlay;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Muted;
            base.OnRenderArrow(e);
        }
    }

    private sealed class MenuColors : ProfessionalColorTable
    {
        public override Color MenuStripGradientBegin => Crust;
        public override Color MenuStripGradientEnd => Crust;
        public override Color ToolStripDropDownBackground => Mantle;
        public override Color ImageMarginGradientBegin => Mantle;
        public override Color ImageMarginGradientMiddle => Mantle;
        public override Color ImageMarginGradientEnd => Mantle;
        public override Color MenuItemSelected => Surface;
        public override Color MenuItemSelectedGradientBegin => Surface;
        public override Color MenuItemSelectedGradientEnd => Surface;
        public override Color MenuItemPressedGradientBegin => Surface;
        public override Color MenuItemPressedGradientMiddle => Surface;
        public override Color MenuItemPressedGradientEnd => Surface;
        public override Color MenuItemBorder => Surface1;
        public override Color MenuBorder => Surface1;
        public override Color SeparatorLight => Surface;
        public override Color SeparatorDark => Surface;
    }
}
