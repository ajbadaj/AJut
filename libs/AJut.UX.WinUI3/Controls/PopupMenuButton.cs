namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using Microsoft.UI.Xaml;
    using Microsoft.UI.Xaml.Controls;
    using Microsoft.UI.Xaml.Controls.Primitives;
    using Microsoft.UI.Xaml.Media;
    using DPUtils = AJut.UX.DPUtils<PopupMenuButton>;

    /// <summary>
    /// A toggle that opens a MenuFlyout of <see cref="MenuItems"/> (MenuFlyoutItem, MenuFlyoutSeparator,
    /// MenuFlyoutSubItem and the rest) below itself. It is an <see cref="AJutToggleButton"/>, checked while its menu is
    /// open, so it draws its checked look then, and every AJut button member (per state brushes, the accent, IsGhost,
    /// IsSymbolColored) works on it. <see cref="IsOpen"/> stays in step with IsChecked.
    /// </summary>
    /// <remarks>
    /// The flyout manages its own dismissal: opening and closing it, from a click, from IsOpen or from the flyout's own
    /// light dismiss, sets IsChecked and IsOpen to match. Its default style starts the accent on the system accent, which
    /// drives the open (checked) look, as it always has.
    ///
    /// It was a Control hosting a toggle before the AJut button family; ButtonContent and ButtonContentTemplate stay, as
    /// Content and ContentTemplate under their old names, and BorderBrush is still its resting border (the unchecked
    /// NormalBorderBrush), which the AJut theme's style sets, unless NormalBorderBrush is set directly.
    /// </remarks>
    public class PopupMenuButton : AJutToggleButton
    {
        private MenuFlyout m_flyout;
        private bool m_blockReentrancy;

        // While another menu borrows the items (LendMenuItems), the button's own menu stays empty and is not rebuilt
        private bool m_areMenuItemsLent;

        // The brush last copied from BorderBrush onto NormalBorderBrush, so a NormalBorderBrush set directly since (any
        //  other value) is told apart from the copy and left alone
        private Brush m_mappedBorderBrush;

        // ===========[ Setup/Construction/Teardown ]===================================
        public PopupMenuButton ()
        {
            this.DefaultStyleKey = typeof(PopupMenuButton);
            this.MenuItems = new ObservableCollection<MenuFlyoutItemBase>();

            // Its own collection and properties, so all of them live exactly as long as the button and need no unsubscribe
            this.MenuItems.CollectionChanged += this.MenuItems_OnCollectionChanged;
            this.RegisterPropertyChangedCallback(IsCheckedProperty, this.OnIsCheckedChanged);
            this.RegisterPropertyChangedCallback(BorderBrushProperty, this.OnBorderBrushChanged);
            this.RebuildFlyout();
        }

        // ===========[ Events ]===================================
        public event EventHandler FlyoutOpened;
        public event EventHandler FlyoutClosed;

        /// <summary>Raised just before the menu shows, so an owner can fill <see cref="MenuItems"/> fresh for it</summary>
        internal event EventHandler FlyoutOpening;

        private void OnIsCheckedChanged (DependencyObject sender, DependencyProperty property)
        {
            if (m_blockReentrancy)
            {
                return;
            }

            if (this.IsChecked == true)
            {
                this.OpenFlyout();
            }
            else
            {
                this.CloseFlyout();
            }
        }

        private void OnIsOpenChanged (bool isOpen)
        {
            if (m_blockReentrancy)
            {
                return;
            }

            if (isOpen)
            {
                this.OpenFlyout();
            }
            else
            {
                this.CloseFlyout();
            }
        }

        // Shipped, BorderBrush was the hosted toggle's resting border, and the AJut theme's PopupMenuButton style still sets
        //  it, so it is copied onto that slot. A NormalBorderBrush set directly, which is anything but the last copy, is
        //  left alone.
        private void OnBorderBrushChanged (DependencyObject sender, DependencyProperty property)
        {
            object current = this.ReadLocalValue(NormalBorderBrushProperty);
            bool isSetDirectly = (current != DependencyProperty.UnsetValue) && !ReferenceEquals(current, m_mappedBorderBrush);
            if (isSetDirectly)
            {
                return;
            }

            m_mappedBorderBrush = this.BorderBrush;
            if (m_mappedBorderBrush == null)
            {
                this.ClearValue(NormalBorderBrushProperty);
                return;
            }

            this.NormalBorderBrush = m_mappedBorderBrush;
        }

        private void Flyout_OnOpened (object sender, object e)
        {
            this.SyncOpenState(true);
            this.FlyoutOpened?.Invoke(this, EventArgs.Empty);
        }

        private void Flyout_OnClosed (object sender, object e)
        {
            this.SyncOpenState(false);
            this.FlyoutClosed?.Invoke(this, EventArgs.Empty);
        }

        private void MenuItems_OnCollectionChanged (object sender, NotifyCollectionChangedEventArgs e) => this.RebuildFlyout();

        private void MenuItem_OnClick (object sender, RoutedEventArgs e) => this.CloseFlyout();

        // ===========[ Dependency Properties ]===================================
        [Obsolete("PopupMenuButton is a toggle itself now: use Content.")]
        public static readonly DependencyProperty ButtonContentProperty = ContentProperty;
        /// <summary>The button's content. Content under its name from before PopupMenuButton was a toggle itself.</summary>
        [Obsolete("PopupMenuButton is a toggle itself now: use Content.")]
        public object ButtonContent
        {
            get => this.Content;
            set => this.Content = value;
        }

        [Obsolete("PopupMenuButton is a toggle itself now: use ContentTemplate.")]
        public static readonly DependencyProperty ButtonContentTemplateProperty = ContentTemplateProperty;
        /// <summary>The template for the button's content. ContentTemplate under its name from before PopupMenuButton was a toggle itself.</summary>
        [Obsolete("PopupMenuButton is a toggle itself now: use ContentTemplate.")]
        public DataTemplate ButtonContentTemplate
        {
            get => this.ContentTemplate;
            set => this.ContentTemplate = value;
        }

        public static readonly DependencyProperty IsOpenProperty = DPUtils.Register(_ => _.IsOpen, (d, e) => d.OnIsOpenChanged(e.NewValue));
        /// <summary>Whether the menu is open, in step with IsChecked. Set it to open or close the menu from code.</summary>
        public bool IsOpen
        {
            get => (bool)this.GetValue(IsOpenProperty);
            set => this.SetValue(IsOpenProperty, value);
        }

        // ===========[ Properties ]===================================
        /// <summary>The menu's items, in order</summary>
        public ObservableCollection<MenuFlyoutItemBase> MenuItems { get; }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Lends the menu's items to another menu, such as a submenu of an overflow menu, since a menu item can sit in one
        /// menu at a time. The button's own menu is empty until <see cref="ReclaimMenuItems"/>.
        /// </summary>
        internal void LendMenuItems (IList<MenuFlyoutItemBase> borrower)
        {
            this.DetachFlyoutItems();
            m_areMenuItemsLent = true;
            foreach (MenuFlyoutItemBase item in this.MenuItems)
            {
                borrower.Add(item);
            }
        }

        /// <summary>Takes back the items <see cref="LendMenuItems"/> lent to borrower, and rebuilds the button's own menu from them</summary>
        internal void ReclaimMenuItems (IList<MenuFlyoutItemBase> borrower)
        {
            borrower.Clear();
            m_areMenuItemsLent = false;
            this.RebuildFlyout();
        }

        // ===========[ Helper Methods ]===================================
        private void SyncOpenState (bool isOpen)
        {
            m_blockReentrancy = true;
            try
            {
                this.IsOpen = isOpen;
                this.IsChecked = isOpen;
            }
            finally
            {
                m_blockReentrancy = false;
            }
        }

        private void OpenFlyout ()
        {
            if (this.XamlRoot == null)
            {
                // Not in a tree yet, so there is nowhere to show it; stay closed
                this.SyncOpenState(false);
                return;
            }

            this.FlyoutOpening?.Invoke(this, EventArgs.Empty);
            m_flyout.ShowAt(this);
        }

        private void CloseFlyout () => m_flyout.Hide();

        // The items outlive each flyout made for them, so every rebuild unhooks the items the last flyout held (a removed
        //  item included) and empties it, before the new flyout takes the current items. Without that each rebuild left
        //  another Click handler on every item that stayed, and the old flyout kept holding them.
        private void RebuildFlyout ()
        {
            if (m_areMenuItemsLent)
            {
                return;
            }

            if (m_flyout != null)
            {
                m_flyout.Opened -= this.Flyout_OnOpened;
                m_flyout.Closed -= this.Flyout_OnClosed;
                this.DetachFlyoutItems();
            }

            m_flyout = new MenuFlyout { Placement = FlyoutPlacementMode.Bottom };
            m_flyout.Opened += this.Flyout_OnOpened;
            m_flyout.Closed += this.Flyout_OnClosed;

            foreach (MenuFlyoutItemBase item in this.MenuItems)
            {
                m_flyout.Items.Add(item);

                // A leaf item closes the menu when it is clicked
                if (item is MenuFlyoutItem flyoutItem)
                {
                    flyoutItem.Click -= this.MenuItem_OnClick;
                    flyoutItem.Click += this.MenuItem_OnClick;
                }
            }
        }

        private void DetachFlyoutItems ()
        {
            foreach (MenuFlyoutItemBase item in m_flyout.Items)
            {
                if (item is MenuFlyoutItem flyoutItem)
                {
                    flyoutItem.Click -= this.MenuItem_OnClick;
                }
            }

            m_flyout.Items.Clear();
        }
    }
}
