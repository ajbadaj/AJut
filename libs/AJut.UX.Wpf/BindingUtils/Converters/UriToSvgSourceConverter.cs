namespace AJut.UX.Converters
{
    using System;
    using System.IO;
    using System.Windows;
    using System.Windows.Resources;

    /// <summary>
    /// Loads the SVG a Uri names as an <see cref="SvgSource"/>, for AJut's Svg control: a file Uri from disk, and a pack or
    /// relative Uri from the app's resources. A Uri it cannot load gives null, and is logged.
    /// </summary>
    public class UriToSvgSourceConverter : SimpleValueConverter<Uri, SvgSource>
    {
        /// <summary>The SVG a Uri names; null for no Uri, or one that cannot be loaded</summary>
        public static SvgSource SvgSourceFor (Uri uri)
        {
            if (uri == null)
            {
                return null;
            }

            try
            {
                if (uri.IsAbsoluteUri && uri.IsFile)
                {
                    return SvgSerialization.LoadSvg(uri.LocalPath);
                }

                StreamResourceInfo resource = Application.GetResourceStream(uri);
                if (resource == null)
                {
                    Logger.LogError($"[SVG] No resource found for the SVG at '{uri}'");
                    return null;
                }

                using (Stream stream = resource.Stream)
                {
                    return SvgSerialization.LoadSvg(stream);
                }
            }
            catch (Exception exc)
            {
                Logger.LogError($"[SVG] Could not load the SVG at '{uri}'", exc);
                return null;
            }
        }

        protected override SvgSource Convert (Uri value) => SvgSourceFor(value);
    }
}
