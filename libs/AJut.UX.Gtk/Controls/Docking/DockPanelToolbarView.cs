namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Docking;
    using AJut.UX.Theming;

    // ===========[ DockPanelToolbarView ]=======================================
    // A row of buttons for adding and showing docked panels, the GTK counterpart of WinUI3's DockPanelAddRemoveToolbar. AJut.UX's
    // DockPanelToolbarController decides everything that isn't a widget: which panel types get a button, which kind, when to rebuild,
    // and what a click does. This only shows the buttons it is handed and passes clicks back.
    //
    // A single instance panel type gets a DockPanelShowHideToggleButton, on while its panel shows; any other gets a
    // DockPanelAddButton, which adds another. The controller follows the docking manager's UISyncVM only while this is in a window, so
    // a long lived manager never keeps a toolbar that was dropped. That also means it has no buttons until it is in one.
    [GObject.Subclass<ThemedView>]
    public partial class DockPanelToolbarView : ThemedView, IDockPanelToolbarHost
    {
        private const int kSpaceBetween = 4;
        private const int kSpaceAround = 4;

        private readonly Gtk.Box m_row = Gtk.Box.New(Gtk.Orientation.Horizontal, kSpaceBetween);
        private readonly List<DockPanelToolbarButton> m_buttonViews = new List<DockPanelToolbarButton>();
        private DockPanelToolbarController m_controller;
        private IReadOnlyList<DockPanelToolbarController.Button> m_buttons = Array.Empty<DockPanelToolbarController.Button>();

        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a toolbar with no manager yet</summary>
        public static new DockPanelToolbarView New () => NewWithProperties(Array.Empty<GObject.ConstructArgument>());

        partial void Initialize ()
        {
            this.AccessibleRole = Gtk.AccessibleRole.Toolbar;
            this.BackgroundColorKey = AJutThemeKeys.DockPanelToolbar_NormalBackground;
            this.BorderColorKey = AJutThemeKeys.DockPanelToolbar_NormalBorderBrush;
            this.BorderThickness = 1.0;

            m_row.SetMarginTop(kSpaceAround);
            m_row.SetMarginBottom(kSpaceAround);
            m_row.SetMarginStart(kSpaceAround);
            m_row.SetMarginEnd(kSpaceAround);
            this.Child = m_row;

            // It starts out in no window. Being realized is what says it is in one: a closed window stays the root of what was in it.
            m_controller = new DockPanelToolbarController(this);
            m_controller.OnDetached();
            this.OnRealize += this.OnOwnRealize;
            this.OnUnrealize += this.OnOwnUnrealize;
        }

        // ===========[ Events ]================================================
        private void OnOwnRealize (Gtk.Widget sender, EventArgs e) => m_controller.OnAttached();
        private void OnOwnUnrealize (Gtk.Widget sender, EventArgs e) => m_controller.OnDetached();

        // ===========[ Properties ]============================================
        /// <summary>The docking manager whose panels the buttons add and show</summary>
        public IDockingManager DockingManager
        {
            get => m_controller.DockingManager;
            set => m_controller.DockingManager = value;
        }

        /// <summary>The buttons showing now, in order</summary>
        internal IReadOnlyList<DockPanelToolbarButton> ButtonViews => m_buttonViews;

        // ===========[ Public Interface Methods ]==============================
        /// <summary>One of the toolbar's buttons was clicked. Each tells its toolbar itself.</summary>
        internal void OnButtonClicked (DockPanelToolbarButton view)
        {
            int index = m_buttonViews.IndexOf(view);
            if (index >= 0)
            {
                m_controller.OnButtonActivated(m_buttons[index]);
            }
        }

        // ===========[ IDockPanelToolbarHost Implementations ]=================
        void IDockPanelToolbarHost.ShowButtons (IReadOnlyList<DockPanelToolbarController.Button> buttons)
        {
            // Cleared first: taking a button out moves the focus, and what hears of that should not find it here still
            DockPanelToolbarButton[] previous = m_buttonViews.ToArray();
            m_buttonViews.Clear();
            foreach (DockPanelToolbarButton view in previous)
            {
                m_row.Remove(view);
            }

            m_buttons = buttons;
            foreach (DockPanelToolbarController.Button button in buttons)
            {
                DockPanelToolbarButton view = button.IsToggle ? DockPanelShowHideToggleButton.New() : DockPanelAddButton.New();
                view.Title = button.Label;
                view.SetTooltipText(button.Label);
                view.SetValign(Gtk.Align.Center);
                m_buttonViews.Add(view);
                m_row.Append(view);
            }

            ((IDockPanelToolbarHost)this).RefreshButtonStates();
        }

        void IDockPanelToolbarHost.RefreshButtonStates ()
        {
            for (int index = 0; index < m_buttonViews.Count; ++index)
            {
                if (m_buttonViews[index] is DockPanelShowHideToggleButton toggle)
                {
                    toggle.IsChecked = m_buttons[index].IsChecked;
                }
            }
        }
    }
}
