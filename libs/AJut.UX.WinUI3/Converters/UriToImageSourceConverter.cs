namespace AJut.UX.Converters
{
    using System;
    using Microsoft.UI.Xaml.Media;
    using Microsoft.UI.Xaml.Media.Imaging;

    /// <summary>
    /// Loads the image a Uri names: an SvgImageSource when the Uri ends in .svg, which a BitmapImage cannot draw, and a
    /// BitmapImage otherwise
    /// </summary>
    public class UriToImageSourceConverter : SimpleValueConverter<Uri, ImageSource>
    {
        private const string kSvgExtension = ".svg";

        /// <summary>The image a Uri names, an SVG by its extension; null for no Uri</summary>
        public static ImageSource ImageSourceFor (Uri uri)
        {
            if (uri == null)
            {
                return null;
            }

            string path = uri.IsAbsoluteUri ? uri.AbsolutePath : uri.OriginalString;
            return path.EndsWith(kSvgExtension, StringComparison.OrdinalIgnoreCase)
                ? new SvgImageSource(uri)
                : new BitmapImage(uri);
        }

        protected override ImageSource Convert (Uri value) => ImageSourceFor(value);
    }
}
