namespace AJutShowRoomAndroid
{
    using System.Collections;
    using System.Linq;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using Android.Views;
    using Android.Widget;

    /// <summary>
    /// The ToggleStrip demo: its markup is most of it, and the None and All strips show their SelectedItems under them,
    /// since neither choice is ever in it.
    /// </summary>
    public sealed class ToggleStripPage : ShowroomPage
    {
        private ToggleStrip? m_choicesStrip;
        private TextView? m_choicesValue;
        private ToggleStrip? m_choicesLastStrip;
        private TextView? m_choicesLastValue;
        private ToggleStrip? m_choicesSingleStrip;
        private TextView? m_choicesSingleValue;

        // ===========[ Properties ]===================================
        public override string Title => "ToggleStrip";

        public override int LayoutId => Resource.Layout.demo_toggle_strip;

        public override int MarkupSourceId => Resource.Raw.demo_toggle_strip_source;

        // ===========[ Public Interface Methods ]===================================
        public override void Bind (View root, MainActivity host, BindingSet binder)
        {
            m_choicesStrip = root.FindViewById<ToggleStrip>(Resource.Id.demo_choices_strip)!;
            m_choicesValue = root.FindViewById<TextView>(Resource.Id.demo_choices_value)!;
            m_choicesLastStrip = root.FindViewById<ToggleStrip>(Resource.Id.demo_choices_last_strip)!;
            m_choicesLastValue = root.FindViewById<TextView>(Resource.Id.demo_choices_last_value)!;
            m_choicesSingleStrip = root.FindViewById<ToggleStrip>(Resource.Id.demo_choices_single_strip)!;
            m_choicesSingleValue = root.FindViewById<TextView>(Resource.Id.demo_choices_single_value)!;

            m_choicesStrip.SelectionChanged += this.ChoicesStrip_OnSelectionChanged;
            m_choicesLastStrip.SelectionChanged += this.ChoicesLastStrip_OnSelectionChanged;
            m_choicesSingleStrip.SelectionChanged += this.ChoicesSingleStrip_OnSelectionChanged;

            m_choicesValue.Text = SelectionText(m_choicesStrip.SelectedItems);
            m_choicesLastValue.Text = SelectionText(m_choicesLastStrip.SelectedItems);
            m_choicesSingleValue.Text = SelectionText(m_choicesSingleStrip.SelectedItems);
        }

        public override void Unbind ()
        {
            if (m_choicesStrip != null)
            {
                m_choicesStrip.SelectionChanged -= this.ChoicesStrip_OnSelectionChanged;
            }

            if (m_choicesLastStrip != null)
            {
                m_choicesLastStrip.SelectionChanged -= this.ChoicesLastStrip_OnSelectionChanged;
            }

            if (m_choicesSingleStrip != null)
            {
                m_choicesSingleStrip.SelectionChanged -= this.ChoicesSingleStrip_OnSelectionChanged;
            }

            m_choicesStrip = null;
            m_choicesValue = null;
            m_choicesLastStrip = null;
            m_choicesLastValue = null;
            m_choicesSingleStrip = null;
            m_choicesSingleValue = null;
        }

        // ===========[ Helper Methods ]===================================
        private static string SelectionText (IList selected)
        {
            string items = (selected.Count > 0) ? string.Join(", ", selected.Cast<object>()) : "nothing";
            return $"SelectedItems: {items}";
        }

        private void ChoicesStrip_OnSelectionChanged (object? sender, ToggleStripSelectionChange e)
        {
            m_choicesValue!.Text = SelectionText(m_choicesStrip!.SelectedItems);
        }

        private void ChoicesLastStrip_OnSelectionChanged (object? sender, ToggleStripSelectionChange e)
        {
            m_choicesLastValue!.Text = SelectionText(m_choicesLastStrip!.SelectedItems);
        }

        private void ChoicesSingleStrip_OnSelectionChanged (object? sender, ToggleStripSelectionChange e)
        {
            m_choicesSingleValue!.Text = SelectionText(m_choicesSingleStrip!.SelectedItems);
        }
    }
}
