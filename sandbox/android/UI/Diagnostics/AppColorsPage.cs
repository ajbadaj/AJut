namespace AJutShowRoomAndroid
{
    using System;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Theming;
    using Android.Views;
    using Android.Widget;

    /// <summary>
    /// An app's own colors over AJut's palette (<see cref="ThemeColors.SetThemedColor"/>). The switch lays a purple family
    /// and a warm panel over it, for the whole showroom, so the Theme Tester shows every control in them as well.
    /// </summary>
    public sealed class AppColorsPage : ShowroomPage
    {
        // ===========[ Properties ]===================================
        public override string Title => "App Colors";

        public override int LayoutId => Resource.Layout.page_app_colors;

        // ===========[ Public Interface Methods ]===================================
        public override void Bind (View root, MainActivity host, BindingSet binder)
        {
            ShowroomSettings settings = ShowroomSettings.Instance;
            binder.BindChecked(
                root.FindViewById<Switch>(Resource.Id.app_colors_switch)!,
                settings, nameof(ShowroomSettings.UsesAppColors),
                () => settings.UsesAppColors,
                isOn => this.SwitchAppColors(host, isOn)
            );

            root.FindViewById<EnumComboBox>(Resource.Id.app_colors_combo_box)!.SelectedItem = DayOfWeek.Friday;
            root.FindViewById<EnumToggleStrip>(Resource.Id.app_colors_strip)!.SelectedItem = DayOfWeek.Monday;
        }

        // ===========[ Helper Methods ]===================================
        // Views read their colors as they are made, so the activity is recreated, as for the theme bar's switches
        private void SwitchAppColors (MainActivity host, bool isOn)
        {
            if (ShowroomSettings.Instance.UsesAppColors != isOn)
            {
                ShowroomSettings.Instance.UsesAppColors = isOn;
                host.Recreate();
            }
        }
    }
}
