namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Media;

    /// <summary>
    /// Picks the look an AJutToolbar item's Icon gets from what the icon is: an IconSource, an ImageSource, a Geometry, a
    /// Uri (an SVG or a bitmap) or text (a symbol font glyph, an emoji or a word, per <see cref="IconText"/>). The bar's
    /// item styles set one up with a template for each; an item's IconTemplate takes over from it.
    /// </summary>
    public class AJutToolbarIconTemplateSelector : DataTemplateSelector
    {
        // ===========[ Properties ]===================================
        /// <summary>For an IconSource, such as a SymbolIconSource</summary>
        public DataTemplate IconSourceTemplate { get; set; }

        /// <summary>For an ImageSource, an SvgImageSource included</summary>
        public DataTemplate ImageSourceTemplate { get; set; }

        /// <summary>For a Geometry, drawn in the item's text color</summary>
        public DataTemplate GeometryTemplate { get; set; }

        /// <summary>For a Uri, loaded as an SVG when it ends in .svg and as a bitmap otherwise</summary>
        public DataTemplate UriTemplate { get; set; }

        /// <summary>For text that is a symbol font glyph</summary>
        public DataTemplate SymbolGlyphTemplate { get; set; }

        /// <summary>For text that is an emoji</summary>
        public DataTemplate EmojiTemplate { get; set; }

        /// <summary>For any other text</summary>
        public DataTemplate TextTemplate { get; set; }

        // ===========[ Public Interface Methods ]===================================
        protected override DataTemplate SelectTemplateCore (object item)
        {
            return item switch
            {
                IconSource => this.IconSourceTemplate,
                ImageSource => this.ImageSourceTemplate,
                Geometry => this.GeometryTemplate,
                Uri => this.UriTemplate,
                string text => IconText.Classify(text) switch
                {
                    eIconTextKind.SymbolGlyph => this.SymbolGlyphTemplate,
                    eIconTextKind.Emoji => this.EmojiTemplate,
                    _ => this.TextTemplate,
                },
                _ => null,
            };
        }

        protected override DataTemplate SelectTemplateCore (object item, DependencyObject container) => this.SelectTemplateCore(item);
    }
}
