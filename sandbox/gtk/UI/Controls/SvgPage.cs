namespace AJutShowRoomGtk.UI.Controls
{
    using System.IO;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;

    public sealed class SvgPage : ShowroomPage
    {
        // A 24 unit star on a viewBox: a polygon and a circle, with the star's paint set on its group
        private const string kStarIcon = @"<svg width=""24"" height=""24"" viewBox=""0 0 24 24"" xmlns=""http://www.w3.org/2000/svg"">
  <g fill=""#FFC107"" stroke=""#E65100"" stroke-width=""1"">
    <polygon points=""12,2 15,9 22,9 16.5,13.5 18.5,21 12,16.5 5.5,21 7.5,13.5 2,9 9,9""/>
  </g>
  <circle cx=""12"" cy=""12"" r=""2"" fill=""#E65100""/>
</svg>";

        public SvgPage ()
            : base("Svg", "Draws an svg file through AJut.UX's SvgParsing, the same read WPF's Svg and the phones' Svg views draw from. It draws the file's own colors, so it looks the same with the AJut theme on or off.")
        {
            const int kPenguinSize = 200;
            const int kLargeIconSize = 96;

            this.AddHeading("A file");
            this.AddText("The WPF showroom's penguin, from its own file, fitted into 200 pixels with Stretch = Uniform.");
            using (Stream file = typeof(SvgPage).Assembly.GetManifestResourceStream("PenguinExample.svg"))
            {
                this.AddDemo(MakeSvg(SvgParsing.Parse(file), ePathStretch.Uniform, kPenguinSize));
            }

            this.AddHeading("A small icon");
            this.AddText("A 24 unit icon on a viewBox, made of a polygon and a circle with its paint set on a group, read from text: at its own size, then fitted into 96 pixels, where its outline thickens in step.");
            SvgDocument star = SvgParsing.ParseText(kStarIcon);
            this.AddLabeledDemo("At its own size", MakeSvg(star, ePathStretch.None, -1));
            this.AddLabeledDemo("Fitted into 96 pixels", MakeSvg(star, ePathStretch.Uniform, kLargeIconSize));

            this.AddCode(
@"using Stream file = File.OpenRead(""PenguinExample.svg"");
Svg penguin = Svg.New();
penguin.Source = SvgParsing.Parse(file);
penguin.Stretch = ePathStretch.Uniform;

// Unstretched, an Svg is the size its drawing is. Stretched, it fills the size it is given.
Svg icon = Svg.New();
icon.Source = SvgParsing.ParseText(iconText);"
            );
        }

        /// <summary>The star at its own size, for the Theme Tester page</summary>
        internal static Svg MakeStar () => MakeSvg(SvgParsing.ParseText(kStarIcon), ePathStretch.None, -1);

        private static Svg MakeSvg (SvgDocument source, ePathStretch stretch, int size)
        {
            Svg svg = Svg.New();
            svg.Source = source;
            svg.Stretch = stretch;
            svg.SetSizeRequest(size, size);
            svg.SetValign(Gtk.Align.Center);
            return svg;
        }
    }
}
