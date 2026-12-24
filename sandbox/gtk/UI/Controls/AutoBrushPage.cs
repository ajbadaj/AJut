namespace AJutShowRoomGtk.UI.Controls
{
    using AJut.UX.Controls;
    using AJut.UX.Helpers;

    public sealed class AutoBrushPage : ShowroomPage
    {
        // The colors the WinUI3 showroom shows these same samples in
        private static readonly ColorArgb kDarkRed = new ColorArgb(0xFF, 0x8B, 0x00, 0x00);
        private static readonly ColorArgb kGold = new ColorArgb(0xFF, 0xFF, 0xD7, 0x00);
        private static readonly ColorArgb kForestGreen = new ColorArgb(0xFF, 0x18, 0x6E, 0x11);

        public AutoBrushPage ()
            : base("Auto Brush", "Everything here comes from one color. The derivation is in AJut.UX, toolkit free: InteractiveSurfaceColors.BuildFromAccent derives every state from one accent, AJutColorHelper holds the color math under it (PickReadableForeground, Lighten, Darken, AdjustLightness, IsDark, GetContrastRatio), and AutoBrushBorderRules.TryDerive is the resting look AutoBrushBorder takes. An AJut button runs the same derivation through its PropagatedAccentColor, shown on the AJutButton page.")
        {
            const int kPillSpacing = 12;

            this.AddHeading("AutoBrushBorder");
            this.AddText("A pill that derives its border color and its content's text color from its background. Every label and symbolic icon inside takes the derived color. The default background is the accent, AJut's with the theme loaded and GTK's without it.");

            Gtk.Box pills = Gtk.Box.New(Gtk.Orientation.Horizontal, kPillSpacing);
            pills.Append(MakePill("Default"));
            pills.Append(MakePill("Dark Red", kDarkRed));
            pills.Append(MakePill("Gold", kGold));
            pills.Append(MakeIconPill("Icon and text", kForestGreen));
            this.AddDemo(pills);

            this.AddText("With no background there is nothing to derive from, so it has no border, and its text is the themed button text color.");
            AutoBrushBorder clear = MakePill("No background");
            clear.BackgroundColor = null;
            this.AddDemo(clear);

            this.AddCode(
@"AutoBrushBorder pill = AutoBrushBorder.New();
pill.Text = ""Gold"";
pill.BackgroundColor = new ColorArgb(0xFF, 0xFF, 0xD7, 0x00);"
            );
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>A pill with text in it, in the default background unless given one</summary>
        internal static AutoBrushBorder MakePill (string text, ColorArgb? background = null)
        {
            AutoBrushBorder pill = AutoBrushBorder.New();
            pill.Text = text;
            if (background != null)
            {
                pill.BackgroundColor = background;
            }

            return pill;
        }

        internal static AutoBrushBorder MakeIconPill (string text, ColorArgb background)
        {
            const int kIconSpacing = 6;

            Gtk.Box iconAndText = Gtk.Box.New(Gtk.Orientation.Horizontal, kIconSpacing);
            iconAndText.Append(Gtk.Image.NewFromIconName("object-select-symbolic"));
            iconAndText.Append(Gtk.Label.New(text));

            AutoBrushBorder pill = AutoBrushBorder.New();
            pill.BackgroundColor = background;
            pill.Content = iconAndText;
            return pill;
        }
    }
}
