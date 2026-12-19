namespace AJutShowRoomAndroid
{
    using System;
    using System.Linq;
    using AJut;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using Android.Views;
    using Android.Widget;

    /// <summary>
    /// The EnumToggleStrip demo: a single-select strip with an excluded value, a [Flags] multi-select strip, and strips
    /// with None and All choices, each showing its SelectedItem and SelectedItems under it.
    /// </summary>
    public sealed class EnumToggleStripPage : ShowroomPage
    {
        private readonly DemoSettings m_settings = new DemoSettings();
        private EnumToggleStrip? m_seasonsStrip;
        private TextView? m_seasonsValue;
        private EnumToggleStrip? m_toppingsStrip;
        private TextView? m_toppingsValue;
        private EnumToggleStrip? m_modeStrip;
        private TextView? m_modeValue;

        public override string Title => "EnumToggleStrip";

        public override int LayoutId => Resource.Layout.demo_enum_toggle_strip;

        public override int MarkupSourceId => Resource.Raw.demo_enum_toggle_strip_source;

        public override void Bind (View root, MainActivity host, BindingSet binder)
        {
            binder.BindSelectedValue(root.FindViewById<EnumToggleStrip>(Resource.Id.demo_enum_strip)!, m_settings, nameof(DemoSettings.Weather), () => m_settings.Weather, value => m_settings.Weather = value);
            binder.BindLabel(root.FindViewById<TextView>(Resource.Id.demo_enum_value)!, m_settings, nameof(DemoSettings.Weather), () => $"Weather = {m_settings.Weather}");
            binder.BindSelectedValue(root.FindViewById<EnumToggleStrip>(Resource.Id.demo_enum_strip_vertical)!, m_settings, nameof(DemoSettings.Weather), () => m_settings.Weather, value => m_settings.Weather = value);

            binder.BindSelectedValue(root.FindViewById<EnumToggleStrip>(Resource.Id.demo_flags_strip)!, m_settings, nameof(DemoSettings.Days), () => m_settings.Days, value => m_settings.Days = value);
            binder.BindLabel(root.FindViewById<TextView>(Resource.Id.demo_flags_value)!, m_settings, nameof(DemoSettings.Days), () => $"Days = {m_settings.Days}");

            // The None and All strips take their enum type from the first value they are given
            m_seasonsStrip = root.FindViewById<EnumToggleStrip>(Resource.Id.demo_seasons_strip)!;
            m_seasonsValue = root.FindViewById<TextView>(Resource.Id.demo_seasons_value)!;
            m_toppingsStrip = root.FindViewById<EnumToggleStrip>(Resource.Id.demo_choices_toppings_strip)!;
            m_toppingsValue = root.FindViewById<TextView>(Resource.Id.demo_choices_toppings_value)!;
            m_modeStrip = root.FindViewById<EnumToggleStrip>(Resource.Id.demo_choices_mode_strip)!;
            m_modeValue = root.FindViewById<TextView>(Resource.Id.demo_choices_mode_value)!;

            m_seasonsStrip.SelectedItem = eSeasons.Summer;
            m_toppingsStrip.SelectedItem = eToppings.Cheese;
            m_modeStrip.SelectedItem = eDisplayMode.Standard;

            m_seasonsStrip.SelectedItemChanged += this.SeasonsStrip_OnSelectedItemChanged;
            m_toppingsStrip.SelectedItemChanged += this.ToppingsStrip_OnSelectedItemChanged;
            m_modeStrip.SelectedItemChanged += this.ModeStrip_OnSelectedItemChanged;

            m_seasonsValue.Text = ValueText(m_seasonsStrip);
            m_toppingsValue.Text = ValueText(m_toppingsStrip);
            m_modeValue.Text = ValueText(m_modeStrip);
        }

        public override void Unbind ()
        {
            if (m_seasonsStrip != null)
            {
                m_seasonsStrip.SelectedItemChanged -= this.SeasonsStrip_OnSelectedItemChanged;
            }

            if (m_toppingsStrip != null)
            {
                m_toppingsStrip.SelectedItemChanged -= this.ToppingsStrip_OnSelectedItemChanged;
            }

            if (m_modeStrip != null)
            {
                m_modeStrip.SelectedItemChanged -= this.ModeStrip_OnSelectedItemChanged;
            }

            m_seasonsStrip = null;
            m_seasonsValue = null;
            m_toppingsStrip = null;
            m_toppingsValue = null;
            m_modeStrip = null;
            m_modeValue = null;
        }

        // ===========[ Helper Methods ]===================================
        private static string ValueText (EnumToggleStrip strip)
        {
            string items = (strip.SelectedItems.Count > 0) ? string.Join(", ", strip.SelectedItems.Cast<object>()) : "nothing";
            return $"SelectedItem: {strip.SelectedItem?.ToString() ?? "null"}, SelectedItems: {items}";
        }

        private void SeasonsStrip_OnSelectedItemChanged (object? sender, EventArgs<object?> e)
        {
            m_seasonsValue!.Text = ValueText(m_seasonsStrip!);
        }

        private void ToppingsStrip_OnSelectedItemChanged (object? sender, EventArgs<object?> e)
        {
            m_toppingsValue!.Text = ValueText(m_toppingsStrip!);
        }

        private void ModeStrip_OnSelectedItemChanged (object? sender, EventArgs<object?> e)
        {
            m_modeValue!.Text = ValueText(m_modeStrip!);
        }

        // ===========[ Subclasses/structs ]===================================
        public enum eWeather
        {
            Sunny,
            Cloudy,
            Rainy,
            [ExcludeFromSelection]
            Unknown,
        }

        [Flags]
        public enum eWeekend
        {
            None = 0,
            Friday = 1,
            Saturday = 2,
            Sunday = 4,
        }

        /// <summary>A [Flags] enum that declares its own None and All, which a multi-select strip shows as its None and All choices where the enum puts them</summary>
        [Flags]
        public enum eSeasons
        {
            None = 0,
            Spring = 1 << 0,
            Summer = 1 << 1,
            Autumn = 1 << 2,
            Winter = 1 << 3,
            All = Spring | Summer | Autumn | Winter,
        }

        /// <summary>A [Flags] enum that declares None but no All, so its strip adds an All with ajutAddAll</summary>
        [Flags]
        public enum eToppings
        {
            None = 0,
            Cheese = 1 << 0,
            Mushrooms = 1 << 1,
            Olives = 1 << 2,
            Pepperoni = 1 << 3,
        }

        /// <summary>A plain enum, so its strip adds a None with ajutAddNone</summary>
        public enum eDisplayMode
        {
            Compact,
            Standard,
            Comfortable,
        }

        private sealed class DemoSettings : NotifyPropertyChanged
        {
            private eWeather m_weather = eWeather.Cloudy;
            private eWeekend m_days = eWeekend.Saturday | eWeekend.Sunday;

            public eWeather Weather
            {
                get => m_weather;
                set => this.SetAndRaiseIfChanged(ref m_weather, value);
            }

            public eWeekend Days
            {
                get => m_days;
                set => this.SetAndRaiseIfChanged(ref m_days, value);
            }
        }
    }
}
