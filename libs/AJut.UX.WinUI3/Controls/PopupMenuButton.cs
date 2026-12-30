namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Linq;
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
        private readonly MenuFlyout m_flyout = new MenuFlyout { Placement = FlyoutPlacementMode.Bottom };
        private bool m_blockReentrancy;

        // The entries taken out of the menu while it is on screen, which it may still be holding on to
        private readonly HashSet<MenuFlyoutItemBase> m_takenFromOpenMenu = new HashSet<MenuFlyoutItemBase>();
        private bool m_hasOpened;
        private bool m_isRefillOwed;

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
            m_flyout.Opened += this.Flyout_OnOpened;
            m_flyout.Closed += this.Flyout_OnClosed;
            this.RegisterPropertyChangedCallback(IsCheckedProperty, this.OnIsCheckedChanged);
            this.RegisterPropertyChangedCallback(BorderBrushProperty, this.OnBorderBrushChanged);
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
            m_hasOpened = true;
            this.SyncOpenState(true);
            this.FlyoutOpened?.Invoke(this, EventArgs.Empty);
        }

        private void Flyout_OnClosed (object sender, object e)
        {
            m_hasOpened = false;
            m_takenFromOpenMenu.Clear();
            this.SyncOpenState(false);
            this.FlyoutClosed?.Invoke(this, EventArgs.Empty);
        }

        // The one flyout follows MenuItems change by change, so an open menu shows an entry being added, removed or replaced,
        //  and stays open.
        //
        // An element has one parent at a time, and a menu on screen holds on to an entry for a moment after it is taken out of
        //  Items: putting it back too soon throws "Element is already the child of another element". So when an open menu is
        //  asked to take back an entry it just gave up (a move, or a sort), it closes, and is filled again as it next opens.
        private void MenuItems_OnCollectionChanged (object sender, NotifyCollectionChangedEventArgs e)
        {
            // 1. What left goes at once, so it is free to go in another menu
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                this.EmptyFlyout();
            }
            else if (e.OldItems != null)
            {
                foreach (MenuFlyoutItemBase item in e.OldItems)
                {
                    this.RemoveFlyoutItem(item);
                }
            }

            // 2. What came in goes to its place, unless the menu may still be holding it
            if (e.NewItems == null)
            {
                return;
            }

            if (!m_isRefillOwed && this.IsFlyoutOnScreen && e.NewItems.Cast<MenuFlyoutItemBase>().Any(m_takenFromOpenMenu.Contains))
            {
                m_isRefillOwed = true;
                this.CloseFlyout();
            }

            if (m_isRefillOwed)
            {
                return;
            }

            for (int added = 0; added < e.NewItems.Count; ++added)
            {
                this.InsertFlyoutItem(e.NewStartingIndex + added, (MenuFlyoutItemBase)e.NewItems[added]);
            }
        }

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

        // The flyout says it is open before it raises Opened, and may say it is not before it raises Closed
        private bool IsFlyoutOnScreen => m_flyout.IsOpen || m_hasOpened;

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
            if (m_isRefillOwed)
            {
                m_isRefillOwed = false;
                this.EmptyFlyout();
                foreach (MenuFlyoutItemBase item in this.MenuItems)
                {
                    this.InsertFlyoutItem(m_flyout.Items.Count, item);
                }
            }

            m_flyout.ShowAt(this);
        }

        private void CloseFlyout () => m_flyout.Hide();

        private void InsertFlyoutItem (int index, MenuFlyoutItemBase item)
        {
            m_flyout.Items.Insert(index, item);

            // A leaf item closes the menu when it is clicked
            if (item is MenuFlyoutItem flyoutItem)
            {
                flyoutItem.Click -= this.MenuItem_OnClick;
                flyoutItem.Click += this.MenuItem_OnClick;
            }
        }

        private void EmptyFlyout ()
        {
            foreach (MenuFlyoutItemBase item in m_flyout.Items.ToList())
            {
                this.RemoveFlyoutItem(item);
            }
        }

        // An item outlives its place in the menu, so it is unhooked as it leaves
        private void RemoveFlyoutItem (MenuFlyoutItemBase item)
        {
            if (item is MenuFlyoutItem flyoutItem)
            {
                flyoutItem.Click -= this.MenuItem_OnClick;
            }

            if (this.IsFlyoutOnScreen)
            {
                m_takenFromOpenMenu.Add(item);
            }

            m_flyout.Items.Remove(item);
        }
    }
}
