namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using AJut;
    using AJut.UX;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;

    /// <summary>The model the ColorEditIngressControl page binds its swatch to</summary>
    public sealed class ColorSampleModel : NotifyPropertyChanged
    {
        private ColorArgb m_tint = new ColorArgb(0xFF, 0x18, 0x6E, 0x11);

        public ColorArgb Tint
        {
            get => m_tint;
            set => this.SetAndRaiseIfChanged(ref m_tint, value);
        }
    }

    public sealed class ColorEditIngressControlPage : ShowroomPage
    {
        private readonly ColorSampleModel m_model = new ColorSampleModel();
        private readonly BindingSet m_bindings = new BindingSet();

        public ColorEditIngressControlPage ()
            : base("ColorEditIngressControl", "A color swatch that opens GTK's color dialog when clicked. The color changes when the dialog is accepted, and UserEditComplete is raised once with the color before and after. EditColor is a ColorArgb, as on AppKit, UIKit, and Android.")
        {
            const int kWide = 120;

            ColorEditIngressControl swatch = ColorEditIngressControl.New();
            m_bindings.BindEditColor(swatch, m_model, nameof(ColorSampleModel.Tint), this.ReadTint, this.WriteTint);
            this.AddLabeledDemo("Tint", swatch);

            Gtk.Label readout = ShowroomStyle.Understated(String.Empty);
            m_bindings.BindLabel(readout, m_model, nameof(ColorSampleModel.Tint), this.ReadTintText);
            this.AddLabeledDemo("Model says", readout);

            ColorEditIngressControl wide = MakeSwatch(new ColorArgb(0x80, 0x35, 0x84, 0xE4));
            wide.SetSizeRequest(kWide, -1);
            this.AddLabeledDemo("Wide, and half see-through", wide);

            ColorEditIngressControl readOnly = MakeSwatch(new ColorArgb(0xFF, 0xE8, 0x11, 0x23));
            readOnly.IsReadOnly = true;
            this.AddLabeledDemo("Read only", readOnly);

            this.AddCode(
@"ColorEditIngressControl swatch = ColorEditIngressControl.New();
bindings.BindEditColor(swatch, model, nameof(Model.Tint), () => model.Tint, value => model.Tint = value);"
            );
        }

        protected override void OnTeardown () => m_bindings.Dispose();

        internal static ColorEditIngressControl MakeSwatch (ColorArgb color)
        {
            ColorEditIngressControl swatch = ColorEditIngressControl.New();
            swatch.EditColor = color;
            return swatch;
        }

        private ColorArgb ReadTint () => m_model.Tint;
        private void WriteTint (ColorArgb value) => m_model.Tint = value;
        private string ReadTintText () => AJutColorHelper.GetSmallestHexString(m_model.Tint.A, m_model.Tint.R, m_model.Tint.G, m_model.Tint.B);
    }
}
