namespace AJut.UX.Theming
{
    using System.Collections.Generic;
    using System.Linq;
    using AJut.Tree;
    using Microsoft.UI.Xaml;

    /// <summary>
    /// Attached properties for what WinUI draws in a window's popup layer, a <see cref="Microsoft.UI.Xaml.Controls.ContentDialog"/>
    /// above all, which has no parent to take the window's theme from.
    /// </summary>
    public static class PopupTheming
    {
        // ===========[ Dependency Properties ]=================================
        /// <summary>
        /// Whether the element takes its window's theme: its <see cref="FrameworkElement.RequestedTheme"/> is set to the
        /// <see cref="FrameworkElement.ActualTheme"/> of its <see cref="XamlRoot"/>'s content as it opens, and follows that
        /// while it is open. The AJut theme's ContentDialog style turns it on, and so does <see cref="ContentDialogService"/>.
        /// Turning it off puts the element's RequestedTheme back to Default.
        /// </summary>
        public static readonly DependencyProperty FollowsWindowThemeProperty = StaticAPUtils.Register(typeof(PopupTheming), GetFollowsWindowTheme, SetFollowsWindowTheme, false, OnFollowsWindowThemeChanged);
        public static bool GetFollowsWindowTheme (DependencyObject obj) => (bool)obj.GetValue(FollowsWindowThemeProperty);
        public static void SetFollowsWindowTheme (DependencyObject obj, bool value) => obj.SetValue(FollowsWindowThemeProperty, value);
        private static void OnFollowsWindowThemeChanged (DependencyObject target, DependencyPropertyChangedEventArgs e)
        {
            if (target is not FrameworkElement element)
            {
                return;
            }

            var follower = element.GetValue(WindowThemeFollowerProperty) as WindowThemeFollower;
            if ((bool)e.NewValue)
            {
                if (follower == null)
                {
                    element.SetValue(WindowThemeFollowerProperty, new WindowThemeFollower(element));
                }
            }
            else if (follower != null)
            {
                follower.Stop();
                element.ClearValue(WindowThemeFollowerProperty);
            }
        }

        // Holds each element's follower for as long as the element lives, and no longer. Typed as object, since the dependency
        //  property system only stores types WinUI knows.
        private static readonly DependencyProperty WindowThemeFollowerProperty = DependencyProperty.RegisterAttached("WindowThemeFollower", typeof(object), typeof(PopupTheming), new PropertyMetadata(null));

        // ===========[ Subclasses/structs ]===================================
        /// <summary>Keeps one element on its window's theme, following the window's content while the element is loaded</summary>
        private sealed class WindowThemeFollower
        {
            private readonly FrameworkElement m_target;
            private FrameworkElement m_followedWindowContent;

            public WindowThemeFollower (FrameworkElement target)
            {
                m_target = target;
                m_target.Loading += this.Target_OnLoading;
                m_target.Unloaded += this.Target_OnUnloaded;

                // Set from a style as the element goes up, or by code just before it is shown, so take the theme now. Only
                //  following it waits until the element is loaded: one that is never shown then holds nothing.
                this.TakeWindowTheme();
                if (m_target.IsLoaded)
                {
                    this.FollowWindowContent();
                }
            }

            public void Stop ()
            {
                m_target.Loading -= this.Target_OnLoading;
                m_target.Unloaded -= this.Target_OnUnloaded;
                this.StopFollowingWindowContent();
                m_target.ClearValue(FrameworkElement.RequestedThemeProperty);
            }

            private void Target_OnLoading (FrameworkElement sender, object args)
            {
                this.TakeWindowTheme();
                this.FollowWindowContent();
            }

            private void Target_OnUnloaded (object sender, RoutedEventArgs e)
            {
                // WinUI can raise a late Unloaded after the element has been loaded again (shown again quickly), and it is
                //  still showing then
                if (!m_target.IsLoaded)
                {
                    this.StopFollowingWindowContent();
                }
            }

            private void WindowContent_OnActualThemeChanged (FrameworkElement sender, object args)
            {
                m_target.RequestedTheme = sender.ActualTheme;

                // WinUI gives everything in the open popup the new theme (its ActualTheme, and every {ThemeResource}), but
                //  raises ActualThemeChanged on none of it: not on the elements in a ContentDialog when its RequestedTheme
                //  changes while it is open, nor when the RequestedTheme of the dialog's own template root changes. On a
                //  page the same change raises it all the way down. So whatever repaints from ActualThemeChanged keeps the
                //  old theme's look until something else repaints it. AJutButton's family paints brushes looked up from
                //  code, so a theme switch while a dialog was open left them resting in the old theme's background until
                //  hovered. A foreground can still look right, since a stock brush whose color is a {ThemeResource} is
                //  recolored in place. Measured in the showroom, 2026-12-16 (the debug fact
                //  stock-buttons-in-a-contentdialog).
                //
                //  So this tells every AJut control in the element that paints from code. An app's own control in a dialog
                //  that repaints on ActualThemeChanged still has the gap, since the interface is AJut's own and internal.
                IEnumerable<DependencyObject> inTarget = TreeTraversal<DependencyObject>.All(
                    m_target,
                    m_target,
                    eTraversalFlowDirection.ThroughChildren,
                    eTraversalStrategy.DepthFirst,
                    includeSelf: false,
                    getChildrenMethodOverride: DependencyObjectXT.GetVisualChildren,
                    getParentMethodOverride: DependencyObjectXT.GetVisualParent
                );

                foreach (IPaintsThemeFromCode control in inTarget.OfType<IPaintsThemeFromCode>())
                {
                    control.OnActualThemeChanged();
                }
            }

            private void TakeWindowTheme ()
            {
                // A ContentDialog (and anything else WinUI shows in a window's popup layer) is drawn outside the window's
                //  content, with no parent to inherit a theme from, so with its RequestedTheme left at Default it takes the
                //  application's theme. AppThemeManager can't change that: WinUI throws if Application.RequestedTheme is set
                //  while the app runs, so it themes each window by setting RequestedTheme on the window's content instead.
                //  The dialog then:
                //   - takes the wrong theme outright when the app's theme isn't Windows' (a Light app on Dark Windows gets a
                //     Dark dialog), and
                //   - even on the right theme, has its {ThemeResource} references in visual states resolve to WinUI's own
                //     brushes, not the app's theme dictionaries, while its style's setters resolve to the app's. Stock
                //     buttons in it rest in the AJut color and hover in WinUI's translucent white, and WinUI's 83 ms
                //     background fade between the two flashes a lighter gray. A ComboBox's list opened from it takes WinUI's
                //     item colors the same way.
                //  An explicit RequestedTheme on the dialog fixes both: everything in it, flyouts and lists opened from it
                //  included, resolves against the app's theme dictionaries for that theme.
                //
                //  The theme is the window content's ActualTheme, read through XamlRoot.Content (the window's Content), so
                //  each window's dialogs take that window's theme, as WindowManager keeps them. Flyouts, menus and a
                //  ComboBox's list shown from an element on a page need none of this: WinUI gives a flyout's presenter its
                //  target's theme, and a ComboBox's list is part of its template. Only what has no element to come from
                //  does. See the debug fact stock-buttons-in-a-contentdialog.
                if (m_target.XamlRoot?.Content is FrameworkElement windowContent)
                {
                    m_target.RequestedTheme = windowContent.ActualTheme;
                }
            }

            private void FollowWindowContent ()
            {
                var windowContent = m_target.XamlRoot?.Content as FrameworkElement;
                if (windowContent == m_followedWindowContent)
                {
                    return;
                }

                this.StopFollowingWindowContent();
                m_followedWindowContent = windowContent;
                if (m_followedWindowContent != null)
                {
                    m_followedWindowContent.ActualThemeChanged -= this.WindowContent_OnActualThemeChanged;
                    m_followedWindowContent.ActualThemeChanged += this.WindowContent_OnActualThemeChanged;
                }
            }

            private void StopFollowingWindowContent ()
            {
                if (m_followedWindowContent != null)
                {
                    m_followedWindowContent.ActualThemeChanged -= this.WindowContent_OnActualThemeChanged;
                    m_followedWindowContent = null;
                }
            }
        }
    }
}
