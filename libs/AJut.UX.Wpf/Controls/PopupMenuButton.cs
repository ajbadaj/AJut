namespace AJut.UX.Controls
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Collections.Specialized;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Controls.Primitives;
    using System.Windows.Input;
    using System.Windows.Markup;
    using System.Windows.Media;
    using AJut.UX.AttachedProperties;
    using DPUtils = AJut.UX.DPUtils<PopupMenuButton>;

    // ===========[ PopupMenuButton ]============================================
    // A button which shows a menu whose items are expressed as the content of
    // this control (see MenuItems).
    //
    // WPF vs WinUI3 platform differences:
    //   - WPF (this file): uses a raw Popup control (PART_Popup) whose IsOpen is
    //     bound two way to IsChecked. MenuItems are WPF MenuItem objects.
    //     IDisposable handles window-reference cleanup.
    //   - WinUI3 counterpart: uses a MenuFlyout, which manages its own dismiss
    //     lifecycle; IsChecked follows its Opened and Closed events. MenuItems are
    //     MenuFlyoutItemBase subtypes.
    /// <summary>
    /// A toggle button that shows a menu while it is checked, the <see cref="MenuItem"/>s of which are expressed as the
    /// content of this control. It is an <see cref="AJutToggleButton"/>, so its own Content is what the button shows, and
    /// its slots, accent and IsGhost style the button directly: the accent drives the checked, menu open, look.
    /// </summary>
    /// <remarks>
    /// Background, BorderBrush, BorderThickness, Padding and the BorderXTA corner radius style the open menu's frame, as
    /// they always have, so the button face draws a one pixel border (a custom shape's outline is one pixel by default to
    /// match) and takes its padding from <see cref="ButtonPadding"/>.
    /// </remarks>
    [ContentProperty(nameof(MenuItems))]
    [TemplatePart(Name = nameof(PART_Popup), Type = typeof(Popup))]
    public class PopupMenuButton : AJutToggleButton, IDisposable
    {
        private Window m_currWindow;

        /// <summary>The menu entries this button has wired up, see <see cref="OnMenuItemsChanged"/></summary>
        private readonly List<Control> m_takenMenuItems = new List<Control>();

        // ===========[ Setup/Construction/Teardown ]===================================
        static PopupMenuButton ()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(PopupMenuButton), new FrameworkPropertyMetadata(typeof(PopupMenuButton)));
        }

        public PopupMenuButton ()
        {
            // The button's own collection and events, so these live exactly as long as it does and need no unsubscribe
            this.MenuItems.CollectionChanged += this.OnMenuItemsChanged;
            this.Loaded += this.OnPopupMenuButtonLoaded;
            this.Unloaded += this.OnPopupMenuButtonUnloaded;
        }

        public override void OnApplyTemplate ()
        {
            if (this.PART_Popup != null)
            {
                this.PART_Popup.Opened -= this.OnPopupOpened;
            }

            base.OnApplyTemplate();
            this.PART_Popup = this.GetTemplateChild(nameof(PART_Popup)) as Popup;
            if (this.PART_Popup != null)
            {
                this.PART_Popup.Opened += this.OnPopupOpened;
            }
        }

        public void Dispose ()
        {
            this.CloseMenu();
            this.ClearWindowRef();
        }

        private void ClearWindowRef ()
        {
            if (m_currWindow != null)
            {
                m_currWindow.LocationChanged -= this.OnCurrWindowMoved;
                m_currWindow.Deactivated -= this.OnCurrWindowDeactivated;
                m_currWindow = null;
            }
        }

        // ===========[ Events ]===================================
        public event EventHandler<EventArgs<Popup>> MenuPopupOpened;

        // ===========[ Dependency Properties ]===================================
        [Obsolete("PopupMenuButton is the button now: style it directly. ButtonStyle has no effect and is removed in the next major version.")]
        public static readonly DependencyProperty ButtonStyleProperty = DPUtils.Register(_ => _.ButtonStyle);
        /// <summary>No longer has an effect: the PopupMenuButton is the button now, so style it directly</summary>
        [Obsolete("PopupMenuButton is the button now: style it directly. ButtonStyle has no effect and is removed in the next major version.")]
        public Style ButtonStyle
        {
            get => (Style)this.GetValue(ButtonStyleProperty);
            set => this.SetValue(ButtonStyleProperty, value);
        }

        [Obsolete("Use Content, which ButtonContent forwards to. ButtonContent is removed in the next major version.")]
        public static readonly DependencyProperty ButtonContentProperty = DPUtils.Register(_ => _.ButtonContent, (d, e) => d.Content = e.NewValue);
        /// <summary>The button's content, the same as <see cref="ContentControl.Content"/>, which it forwards to</summary>
        [Obsolete("Use Content, which ButtonContent forwards to. ButtonContent is removed in the next major version.")]
        public object ButtonContent
        {
            get => this.GetValue(ButtonContentProperty);
            set => this.SetValue(ButtonContentProperty, value);
        }

        [Obsolete("Use ContentTemplate, which ButtonContentTemplate forwards to. ButtonContentTemplate is removed in the next major version.")]
        public static readonly DependencyProperty ButtonContentTemplateProperty = DPUtils.Register(_ => _.ButtonContentTemplate, (d, e) => d.ContentTemplate = e.NewValue);
        /// <summary>The button's content template, the same as <see cref="ContentControl.ContentTemplate"/>, which it forwards to</summary>
        [Obsolete("Use ContentTemplate, which ButtonContentTemplate forwards to. ButtonContentTemplate is removed in the next major version.")]
        public DataTemplate ButtonContentTemplate
        {
            get => (DataTemplate)this.GetValue(ButtonContentTemplateProperty);
            set => this.SetValue(ButtonContentTemplateProperty, value);
        }

        public static readonly DependencyProperty ButtonPaddingProperty = DPUtils.Register(_ => _.ButtonPadding, new Thickness(8, 4, 8, 4));
        /// <summary>The padding inside the button face, since <see cref="Control.Padding"/> is the open menu's</summary>
        public Thickness ButtonPadding
        {
            get => (Thickness)this.GetValue(ButtonPaddingProperty);
            set => this.SetValue(ButtonPaddingProperty, value);
        }

        public static readonly DependencyProperty MenuBackgroundProperty = DPUtils.Register(_ => _.MenuBackground);
        public Brush MenuBackground
        {
            get => (Brush)this.GetValue(MenuBackgroundProperty);
            set => this.SetValue(MenuBackgroundProperty, value);
        }

        public static readonly DependencyProperty MenuShadowColorProperty = DPUtils.Register(_ => _.MenuShadowColor, Colors.Black);
        /// <summary>
        /// The color of the drop shadow under the open menu
        /// </summary>
        public Color MenuShadowColor
        {
            get => (Color)this.GetValue(MenuShadowColorProperty);
            set => this.SetValue(MenuShadowColorProperty, value);
        }

        public static readonly DependencyProperty MenuShadowOpacityProperty = DPUtils.Register(_ => _.MenuShadowOpacity, 1.0);
        /// <summary>
        /// How strong the drop shadow under the open menu is, from 0 to 1
        /// </summary>
        public double MenuShadowOpacity
        {
            get => (double)this.GetValue(MenuShadowOpacityProperty);
            set => this.SetValue(MenuShadowOpacityProperty, value);
        }

        public static readonly DependencyProperty MenuPopupAlignmentProperty = DPUtils.Register(_ => _.MenuPopupAlignment, HorizontalAlignment.Left);
        public HorizontalAlignment MenuPopupAlignment
        {
            get => (HorizontalAlignment)this.GetValue(MenuPopupAlignmentProperty);
            set => this.SetValue(MenuPopupAlignmentProperty, value);
        }

        public static readonly DependencyProperty MenuPopupAnimationProperty = DPUtils.Register(_ => _.MenuPopupAnimation, PopupAnimation.Slide);
        public PopupAnimation MenuPopupAnimation
        {
            get => (PopupAnimation)this.GetValue(MenuPopupAnimationProperty);
            set => this.SetValue(MenuPopupAnimationProperty, value);
        }

        // ===========[ Properties ]===================================
        private Popup PART_Popup { get; set; }

        public ObservableCollection<Control> MenuItems { get; } = new ObservableCollection<Control>();

        /// <summary>The button's content, then the menu entries it parents</summary>
        protected override IEnumerator LogicalChildren
        {
            get
            {
                IEnumerator baseChildren = base.LogicalChildren;
                while (baseChildren != null && baseChildren.MoveNext())
                {
                    yield return baseChildren.Current;
                }

                foreach (Control item in m_takenMenuItems)
                {
                    if (item.Parent == this)
                    {
                        yield return item;
                    }
                }
            }
        }

        // ===========[ Public Interface Methods ]===================================
        // The menu's Popup is in this button's template, so a press anywhere in the open menu that nothing in it handles (its
        //  frame, padding or empty space, a Separator, a disabled item) bubbles up here. ButtonBase would take that as a
        //  press on the button: it takes capture and focus, and on release clicks, which unchecks the button and closes the
        //  menu. A press inside the menu is the menu's, so ButtonBase never sees it.
        protected override void OnMouseLeftButtonDown (MouseButtonEventArgs e)
        {
            if (!this.IsWithinMenu(e))
            {
                base.OnMouseLeftButtonDown(e);
            }
        }

        protected override void OnMouseLeftButtonUp (MouseButtonEventArgs e)
        {
            if (!this.IsWithinMenu(e))
            {
                base.OnMouseLeftButtonUp(e);
            }
        }

        private bool IsWithinMenu (RoutedEventArgs e)
        {
            return (this.PART_Popup?.Child != null)
                && (e.OriginalSource is DependencyObject source)
                && PopupXTA.IsWithin(source, this.PART_Popup);
        }

        // SetCurrentValue rather than a local value, so a binding on IsChecked survives the menu closing
        private void CloseMenu () => this.SetCurrentValue(IsCheckedProperty, false);

        private void OnPopupMenuButtonLoaded (object sender, RoutedEventArgs e)
        {
            this.ClearWindowRef();
            try
            {
                m_currWindow = Window.GetWindow(this);
                m_currWindow.LocationChanged += this.OnCurrWindowMoved;
                m_currWindow.Deactivated += this.OnCurrWindowDeactivated;
            }
            catch (Exception exc)
            {
                Logger.LogError($"Failed to handle loaded properly for {nameof(PopupMenuButton)} - likely error in determining current window, this will lead to window move or focus loss NOT closing the popup.", exc);
            }
        }

        // The window outlives a button taken out of it, so the button lets go of the window's event when it leaves
        private void OnPopupMenuButtonUnloaded (object sender, RoutedEventArgs e)
        {
            this.ClearWindowRef();
        }

        private void OnCurrWindowMoved (object sender, EventArgs e)
        {
            this.CloseMenu();
        }

        // The menu is a Popup the button opens and closes itself, not a ContextMenu, so nothing closes it when the app
        //  loses focus: a ContextMenu closes then because it loses mouse capture, and this Popup never takes capture (a
        //  click away is watched for instead, see PopupXTA.StaysOpenUnlessClickAway). So it closes when its window stops
        //  being the active one, which is what switching to another app or another of this app's windows does. The Popup's
        //  own window never takes activation, so a click inside the open menu leaves the button's window active.
        private void OnCurrWindowDeactivated (object sender, EventArgs e)
        {
            this.CloseMenu();
        }

        // The entries are this button's logical children, which is what makes them open their sub menus on hover. The
        //  menu shows them by ItemsSource, which never parents its items, so without this an entry's logical parent is
        //  the Menu it sits in, and a MenuItem whose parent is a Menu takes the top level roles of a menu bar's headers.
        //  Those open a sub menu on hover only once the bar is in menu mode, which takes a click. Parented by the button,
        //  the entries take the sub menu roles a ContextMenu's entries take, so a sub menu opens on hover after the
        //  system's menu show delay and closes when another entry is hovered. An entry that already has a logical parent
        //  stays with it.
        //
        // A Reset (Clear) carries no old items, so the entries are reconciled against what was taken in before, rather
        //  than read from the change.
        private void OnMenuItemsChanged (object sender, NotifyCollectionChangedEventArgs e)
        {
            // 1. Let go of what left
            for (int index = m_takenMenuItems.Count - 1; index >= 0; --index)
            {
                Control item = m_takenMenuItems[index];
                if (!this.MenuItems.Contains(item))
                {
                    if (item is MenuItem menuItem)
                    {
                        menuItem.Click -= this.OnMenuItemClicked;
                    }

                    if (item.Parent == this)
                    {
                        this.RemoveLogicalChild(item);
                    }

                    m_takenMenuItems.RemoveAt(index);
                }
            }

            // 2. Take in what arrived
            foreach (Control item in this.MenuItems)
            {
                if (m_takenMenuItems.Contains(item))
                {
                    continue;
                }

                if (item is MenuItem menuItem)
                {
                    menuItem.Click -= this.OnMenuItemClicked;
                    menuItem.Click += this.OnMenuItemClicked;
                }

                if (item.Parent == null)
                {
                    this.AddLogicalChild(item);
                }

                m_takenMenuItems.Add(item);
            }
        }

        private void OnMenuItemClicked (object sender, RoutedEventArgs e)
        {
            this.CloseMenu();
        }

        private void OnPopupOpened (object sender, EventArgs e)
        {
            this.PART_Popup.Child.GetFirstChildOf<MenuItem>()?.Focus();
            this.MenuPopupOpened?.Invoke(this, this.PART_Popup);
        }
    }
}
