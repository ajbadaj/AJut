namespace AJut.UX.Controls
{
    using System.Collections.Generic;
    using AJut.UX.PropertyInteraction;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Controls.Primitives;
    using Windows.Foundation;

    /// <summary>
    /// One opening of a PropertyGrid row's right-click menu: "Set to default" first when the row offers it, so it is always
    /// in the same place, then the items added through <see cref="PropertyGrid.RowMenuOpening"/>, with a separator between
    /// the two. It acts on the target the row had when it opened, and lets go of the target and the items when it closes.
    /// </summary>
    internal sealed class PropertyGridRowMenu
    {
        private readonly MenuFlyout m_flyout = new MenuFlyout();
        private MenuFlyoutItem m_setToDefault;
        private PropertyEditTarget m_target;

        // ===========[ Setup/Construction/Teardown ]===================================
        public PropertyGridRowMenu (PropertyGridRowMenuOpeningEventArgs opening)
        {
            if (PropertyGridRowRules.CanResetToDefault(opening.Target, opening.IsGridReadOnly))
            {
                m_target = opening.Target;
                m_setToDefault = new MenuFlyoutItem { Text = "Set to default" };
                m_setToDefault.Click += this.OnSetToDefaultClicked;
                m_flyout.Items.Add(m_setToDefault);

                if (opening.Items.Count > 0)
                {
                    m_flyout.Items.Add(new MenuFlyoutSeparator());
                }
            }

            foreach (MenuFlyoutItemBase item in opening.Items)
            {
                m_flyout.Items.Add(item);
            }
        }

        /// <summary>
        /// Lets go of the target, and of the added items. An app can keep an item of its own, and one still in this menu would
        /// lead back to the row the menu opened on.
        /// </summary>
        public void Release ()
        {
            m_flyout.Closed -= this.OnClosed;
            m_flyout.Items.Clear();
            if (m_setToDefault != null)
            {
                m_setToDefault.Click -= this.OnSetToDefaultClicked;
                m_setToDefault = null;
            }

            m_target = null;
        }

        // ===========[ Properties ]===================================
        /// <summary>Everything in the menu, top to bottom. There is no menu to show when it is empty.</summary>
        public IList<MenuFlyoutItemBase> Items => m_flyout.Items;

        // ===========[ Public Interface Methods ]===================================
        public void ShowAt (FrameworkElement element, Point position)
        {
            m_flyout.Closed -= this.OnClosed;
            m_flyout.Closed += this.OnClosed;
            m_flyout.ShowAt(element, new FlyoutShowOptions { Position = position });
        }

        // ===========[ Helper Methods ]===================================
        private void OnClosed (object sender, object e) => this.Release();
        private void OnSetToDefaultClicked (object sender, RoutedEventArgs e) => m_target?.ResetToDefault();
    }
}
