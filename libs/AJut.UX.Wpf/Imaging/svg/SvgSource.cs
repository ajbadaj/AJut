namespace AJut.UX
{
    using System;
    using System.ComponentModel;
    using System.Globalization;
    using System.IO;
    using System.Windows;
    using System.Windows.Media.Animation;
    using AJut.IO;

    [TypeConverter(typeof(SvgTypeConverter))]
    public class SvgSource : Animatable
    {
        public SvgSource ()
        {
        }

        public SvgSource (SvgTreeElement root, SvgMetadata metadata)
        {
            this.Root = root;
            this.Metadata = metadata;
        }

        public SvgMetadata Metadata { get; set; }
        public SvgTreeElement Root { get; private set; }

        protected override Freezable CreateInstanceCore ()
        {
            return new SvgSource();
        }

        // Each of Freezable's four ways to copy is called on the new copy, with the one it is copied from
        protected override void CloneCore (Freezable sourceFreezable)
        {
            base.CloneCore(sourceFreezable);
            this.CopyDrawingFrom((SvgSource)sourceFreezable);
        }

        protected override void CloneCurrentValueCore (Freezable sourceFreezable)
        {
            base.CloneCurrentValueCore(sourceFreezable);
            this.CopyDrawingFrom((SvgSource)sourceFreezable);
        }

        protected override void GetAsFrozenCore (Freezable sourceFreezable)
        {
            base.GetAsFrozenCore(sourceFreezable);
            this.CopyDrawingFrom((SvgSource)sourceFreezable);
        }

        protected override void GetCurrentValueAsFrozenCore (Freezable sourceFreezable)
        {
            base.GetCurrentValueAsFrozenCore(sourceFreezable);
            this.CopyDrawingFrom((SvgSource)sourceFreezable);
        }

        private void CopyDrawingFrom (SvgSource source)
        {
            this.Root = source.Root?.Duplicate();
            this.Metadata = source.Metadata?.Duplicate();
        }

        public class SvgTypeConverter : FileBasedSourceTypeConverter
        {
            protected override object ConvertFrom (ITypeDescriptorContext context, CultureInfo culture, Stream stream)
            {
                return SvgSerialization.LoadSvg(stream);
            }
        }
    }
}
