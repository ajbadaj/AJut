namespace AJut.UX.Controls
{
    using System;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Media;
    using AJut.UX.Helpers;

    /// <summary>
    /// Picks the look an AJutToolbar item's Icon gets from what the icon is: an ImageSource, an SvgSource, a Geometry, a
    /// Uri (an SVG or a bitmap) or text (a symbol font glyph, an emoji or a word, per <see cref="IconText"/>). The bar's
    /// item styles set one up with a template for each; an item's IconTemplate takes over from it.
    /// </summary>
    public class AJutToolbarIconTemplateSelector : DataTemplateSelector
    {
        private const string kSvgExtension = ".svg";

        // ===========[ Properties ]===================================
        /// <summary>For an ImageSource</summary>
        public DataTemplate ImageSourceTemplate { get; set; }

        /// <summary>For an SvgSource</summary>
        public DataTemplate SvgSourceTemplate { get; set; }

        /// <summary>For a Geometry, drawn in the item's text color</summary>
        public DataTemplate GeometryTemplate { get; set; }

        /// <summary>For a Uri that ends in .svg</summary>
        public DataTemplate SvgUriTemplate { get; set; }

        /// <summary>For any other Uri, loaded as a bitmap</summary>
        public DataTemplate UriTemplate { get; set; }

        /// <summary>For text that is a symbol font glyph</summary>
        public DataTemplate SymbolGlyphTemplate { get; set; }

        /// <summary>For text that is an emoji</summary>
        public DataTemplate EmojiTemplate { get; set; }

        /// <summary>For any other text</summary>
        public DataTemplate TextTemplate { get; set; }

        // ===========[ Public Interface Methods ]===================================
        public override DataTemplate SelectTemplate (object item, DependencyObject container)
        {
            return item switch
            {
                ImageSource => this.ImageSourceTemplate,
                SvgSource => this.SvgSourceTemplate,
                Geometry => this.GeometryTemplate,
                Uri uri => IsSvg(uri) ? this.SvgUriTemplate : this.UriTemplate,
                string text => IconText.Classify(text) switch
                {
                    eIconTextKind.SymbolGlyph => this.SymbolGlyphTemplate,
                    eIconTextKind.Emoji => this.EmojiTemplate,
                    _ => this.TextTemplate,
                },
                _ => null,
            };
        }

        // ===========[ Helper Methods ]===================================
        private static bool IsSvg (Uri uri)
        {
            string path = uri.IsAbsoluteUri ? uri.AbsolutePath : uri.OriginalString;
            return path.EndsWith(kSvgExtension, StringComparison.OrdinalIgnoreCase);
        }
    }
}
