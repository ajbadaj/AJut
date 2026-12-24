namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ PageStackCount ]=============================================
    // A PageStack's page count: up to two numbers and the format's own words around them, with the words ("of") smaller and fainter,
    // in the dot color. Horizontal, the pieces share a baseline, with the words raised a little so they center on the numbers.
    // Vertical, each line is centered under the last. The numbers have the font of the UI around them, so they grow with it. It
    // finds its stack by its parent, so it never keeps one.
    [GObject.Subclass<CustomWidget>]
    internal partial class PageStackCount : CustomWidget
    {
        // Pango's own text form of a list of attributes, for the whole text: https://docs.gtk.org/Pango/method.AttrList.to_string.html
        private static readonly string kWordAttributes = String.Create(
            CultureInfo.InvariantCulture,
            $"0 -1 scale {MobileLook.PageStack.CountWordFontSize / MobileLook.PageStack.CountFontSize:0.###}"
        );

        private readonly List<Piece> m_pieces = new List<Piece>();
        private bool m_isVertical;

        // ===========[ Setup/Construction/Teardown ]===========================
        public static PageStackCount New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.Label;
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>Sets the pieces to draw, and what a screen reader reads for all of them</summary>
        public void SetParts (PageStackRules.PageCountParts parts, bool isVertical, string wholeText)
        {
            m_isVertical = isVertical;
            m_pieces.Clear();
            _Add(parts.LeadingWords, isWord: true);
            _Add(parts.FirstCount, isWord: false);
            _Add(parts.MiddleWords, isWord: true);
            _Add(parts.SecondCount, isWord: false);
            _Add(parts.TrailingWords, isWord: true);
            this.SetAccessibleName(wholeText);
            this.QueueResize();

            void _Add (string text, bool isWord)
            {
                if (String.IsNullOrEmpty(text))
                {
                    return;
                }

                foreach (string line in isVertical ? text.Split('\n') : new[] { text })
                {
                    m_pieces.Add(new Piece(line, isWord));
                }
            }
        }

        protected override void OnMeasure (Gtk.Orientation orientation, int forSize, out int minimum, out int natural)
        {
            this.PlacePieces(null, out double width, out double height);
            minimum = (int)Math.Ceiling(orientation == Gtk.Orientation.Horizontal ? width : height);
            natural = minimum;
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot) => this.PlacePieces(snapshot, out _, out _);

        // ===========[ Helper Methods ]========================================
        // Laid out each time, so it always has the font the widget has now. With no snapshot it only says how much room they take.
        private void PlacePieces (Gtk.Snapshot snapshot, out double width, out double height)
        {
            const double kWordRaise = 2.0;

            // 1. Each piece's text and size
            width = 0.0;
            height = 0.0;
            var placed = new List<PlacedPiece>(m_pieces.Count);
            double highestAscent = 0.0;
            foreach (Piece piece in m_pieces)
            {
                Pango.Layout text = this.MakeText(piece);
                text.GetPixelSize(out int pieceWidth, out int pieceHeight);
                double ascent = (double)text.GetBaseline() / Pango.Constants.SCALE;
                highestAscent = Math.Max(highestAscent, ascent);
                placed.Add(new PlacedPiece(piece.IsWord, text, pieceWidth, pieceHeight, ascent));
                width = m_isVertical ? Math.Max(width, pieceWidth) : width + pieceWidth;
            }

            // 2. How far down each starts, with the highest at the top
            var tops = new double[placed.Count];
            double highestTop = m_isVertical ? 0.0 : Double.MaxValue;
            for (int index = 0; index < placed.Count; ++index)
            {
                if (m_isVertical)
                {
                    tops[index] = height;
                    height += placed[index].Height;
                    continue;
                }

                tops[index] = highestAscent - placed[index].Ascent - (placed[index].IsWord ? kWordRaise : 0.0);
                highestTop = Math.Min(highestTop, tops[index]);
            }

            // 3. Draw them
            ColorArgb countColor = (this.GetParent() is PageStack owner) ? ThemedColors.Get(owner.DotColorKey) : default;
            double left = 0.0;
            for (int index = 0; index < placed.Count; ++index)
            {
                PlacedPiece piece = placed[index];
                double top = tops[index] - highestTop;
                snapshot?.AppendText(
                    piece.Text,
                    m_isVertical ? (width - piece.Width) / 2.0 : left,
                    top,
                    piece.IsWord ? countColor.Faded(MobileLook.PageStack.CountWordOpacity) : countColor
                );
                left += piece.Width;
                height = Math.Max(height, top + piece.Height);
                piece.Text.Dispose();
            }
        }

        private Pango.Layout MakeText (Piece piece)
        {
            Pango.Layout text = this.CreatePangoLayout(piece.Text);
            if (piece.IsWord)
            {
                using (Pango.AttrList attributes = Pango.AttrList.FromString(kWordAttributes))
                {
                    text.SetAttributes(attributes);
                }
            }

            return text;
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>One piece of the count, and whether it is the format's own words rather than a number</summary>
        private readonly record struct Piece (string Text, bool IsWord);

        private readonly record struct PlacedPiece (bool IsWord, Pango.Layout Text, int Width, int Height, double Ascent);
    }
}
