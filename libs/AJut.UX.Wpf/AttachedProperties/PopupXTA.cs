namespace AJut.UX.AttachedProperties
{
    using System;
    using System.Windows;
    using System.Windows.Controls.Primitives;
    using System.Windows.Input;
    using System.Windows.Media;
    using System.Windows.Media.Media3D;

    public static class PopupXTA
    {
        private static readonly APUtilsRegistrationHelper APUtils = new APUtilsRegistrationHelper(typeof(PopupXTA));

        public static DependencyProperty StaysOpenUnlessClickAwayProperty = APUtils.Register(GetStaysOpenUnlessClickAway, SetStaysOpenUnlessClickAway, OnSetupClickAwayInspectorAttachment);
        public static bool GetStaysOpenUnlessClickAway (DependencyObject obj) => (bool)obj.GetValue(StaysOpenUnlessClickAwayProperty);
        public static void SetStaysOpenUnlessClickAway (DependencyObject obj, bool value) => obj.SetValue(StaysOpenUnlessClickAwayProperty, value);
        private static void OnSetupClickAwayInspectorAttachment (DependencyObject target, DependencyPropertyChangedEventArgs<bool> e)
        {
            if (e.NewValue)
            {
                SetAttachedClickAwayInspector(target, new ClickAwayWatcher((Popup)target));
            }
            else
            {
                var inspector = GetAttachedClickAwayInspector(target);
                if (inspector != null)
                {
                    inspector.Dispose();
                    SetAttachedClickAwayInspector(target, null);
                }
            }
        }

        private static DependencyPropertyKey AttachedClickAwayInspectorPropertyKey = APUtils.RegisterReadOnly(GetAttachedClickAwayInspector, SetAttachedClickAwayInspector);
        public static DependencyProperty AttachedClickAwayInspectorProperty = AttachedClickAwayInspectorPropertyKey.DependencyProperty;
        private static ClickAwayWatcher GetAttachedClickAwayInspector (DependencyObject obj) => (ClickAwayWatcher)obj.GetValue(AttachedClickAwayInspectorProperty);
        private static void SetAttachedClickAwayInspector (DependencyObject obj, ClickAwayWatcher value) => obj.SetValue(AttachedClickAwayInspectorPropertyKey, value);


        /// <summary>
        /// Whether a click on <paramref name="clicked"/>, at <paramref name="positionInChild"/> in the coordinates of
        /// <paramref name="target"/>'s child, is away from the popup, and so closes it. A click in a popup opened from
        /// inside the target (a menu, a picker) is not, wherever that popup sits on screen.
        /// </summary>
        internal static bool IsClickAway (Popup target, DependencyObject clicked, Point positionInChild)
        {
            if (IsWithin(clicked, target))
            {
                return false;
            }

            return !target.Child.IsLocalPointInBounds(positionInChild);
        }

        // A popup's content is its own visual tree, in its own window, so a click in a popup opened from inside the target
        //  lands outside the target's bounds, and its visual parents end at that popup's root without reaching the
        //  target. The logical tree does connect them: a popup's child has the popup as its logical parent. So the walk
        //  takes the logical parent first, which steps from a popup's content to its Popup, and the visual parent where
        //  there is none, which climbs out of a control's template, where only the template's root lacks a logical parent.
        internal static bool IsWithin (DependencyObject clicked, Popup target)
        {
            DependencyObject current = clicked;
            while (current != null)
            {
                if ((current == target) || (current == target.Child))
                {
                    return true;
                }

                current = GetLogicalThenVisualParent(current);
            }

            return false;
        }

        /// <summary>
        /// The element at the top of the tree <paramref name="target"/> is in, which every click in that tree passes
        /// through, a click in one of its popups included
        /// </summary>
        internal static UIElement FindRootAbove (Popup target)
        {
            UIElement root = target;
            for (DependencyObject current = target; current != null; current = GetLogicalThenVisualParent(current))
            {
                root = (current as UIElement) ?? root;
            }

            return root;
        }

        private static DependencyObject GetLogicalThenVisualParent (DependencyObject element)
        {
            return LogicalTreeHelper.GetParent(element)
                ?? (((element is Visual) || (element is Visual3D)) ? VisualTreeHelper.GetParent(element) : null);
        }

        private class ClickAwayWatcher : IDisposable
        {
            private Popup m_target;
            private UIElement m_mouseUpWatcher;
            private bool m_previousStaysOpenStatus;

            public ClickAwayWatcher (Popup target)
            {
                m_target = target;

                m_previousStaysOpenStatus = m_target.StaysOpen;
                m_target.SetCurrentValue(Popup.StaysOpenProperty, true);

                m_target.Opened += this.OnTargetOpened;
                m_target.Closed += this.OnTargetClosed;

                if (m_target.IsOpen)
                {
                    this.OnTargetOpened(m_target, EventArgs.Empty);
                }
            }

            public void Dispose ()
            {
                if (m_mouseUpWatcher != null)
                {
                    m_mouseUpWatcher.PreviewMouseUp -= this.OnTargetMouseUp;
                }

                m_mouseUpWatcher = null;
                m_target.SetCurrentValue(Popup.StaysOpenProperty, m_previousStaysOpenStatus);

                m_target.Closed -= this.OnTargetClosed;
                m_target.Opened -= this.OnTargetOpened;
                m_target = null;
            }


            private void OnTargetOpened (object sender, EventArgs e)
            {
                // There is no Window where another toolkit hosts the WPF content (a WinForms ElementHost, an add-in, a bare
                //  HwndSource), and the root of that content hears the same clicks a Window would. A click on the rest of the
                //  host never reaches WPF, so it leaves the popup open.
                m_mouseUpWatcher = Window.GetWindow(m_target) ?? FindRootAbove(m_target);
                m_mouseUpWatcher.PreviewMouseUp -= this.OnTargetMouseUp;
                m_mouseUpWatcher.PreviewMouseUp += this.OnTargetMouseUp;
            }

            private void OnTargetMouseUp (object sender, MouseButtonEventArgs e)
            {
                if (m_mouseUpWatcher != null && e.IsTargetPrimary() && IsClickAway(m_target, e.OriginalSource as DependencyObject, e.GetPosition(m_target.Child)))
                {
                    m_target.SetCurrentValue(Popup.IsOpenProperty, false);

                    // Since we're handling this, we need to release the mouse capture so anything like a button or something that might
                    //  have started to capture the mouse interaction already is stopped
                    Mouse.Captured?.ReleaseMouseCapture();
                    e.Handled = true;
                }
            }

            private void OnTargetClosed (object sender, EventArgs e)
            {
                m_mouseUpWatcher.ReleaseMouseCapture();
                m_mouseUpWatcher.PreviewMouseUp -= this.OnTargetMouseUp;
                m_mouseUpWatcher = null;
            }

        }
    }
}
