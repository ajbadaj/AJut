namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Converters;

    /// <summary>
    /// Hands an AJutToolbar item's Icon to its icon presenter: a Uri as the image it names, anything else as it is. The bar's
    /// item templates bind their icon through this, so a Uri reaches <see cref="AJutToolbarIconTemplateSelector"/> as an
    /// image. A templated icon given as a Uri gets the image too.
    /// </summary>
    public class AJutToolbarIconConverter : SimpleValueConverter<object, object>
    {
        protected override object Convert (object value)
        {
            // WinUI3's binding engine turns a Uri into a string on its way into an object typed target (a ContentPresenter's
            //  Content): the item holds a System.Uri, a binding's converter is handed that Uri, and the target is still given
            //  a string. Bound straight to Content, a Uri icon reached the template selector as text and was drawn as its own
            //  address. A converter runs before that conversion, so this swaps the Uri for the ImageSource it names, which
            //  passes through as it is. Any icon that is not a Uri passes through untouched. WPF hands a Uri through a
            //  binding as it is, so its toolbar has no need of this.
            return value is Uri uri ? UriToImageSourceConverter.ImageSourceFor(uri) : value;
        }
    }
}
