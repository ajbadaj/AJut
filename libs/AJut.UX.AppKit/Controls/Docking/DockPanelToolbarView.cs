namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Docking;
    using AJut.UX.Theming;
    using AppKit;
    using CoreGraphics;
    using Foundation;
    using ObjCRuntime;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    // ===========[ DockPanelToolbarView ]=======================================
    // A row of buttons for adding and showing docked panels, the AppKit counterpart of WinUI3's
    // DockPanelAddRemoveToolbar. AJut.UX's DockPanelToolbarController decides everything that
    // isn't a view: which panel types get a button, which kind, when to rebuild, and what a click
    // does. This only draws the buttons it is handed and passes clicks back.
    //
    // A single instance panel type gets a DockPanelShowHideToggleButton, on while its panel shows;
    // any other gets a DockPanelAddButton, which adds another. The controller follows the docking
    // manager's UISyncVM only while this view is in a window, so a long lived manager never keeps
    // a toolbar that was dropped without being cleaned up.
    public class DockPanelToolbarView : ThemedView, IDockPanelToolbarHost
    {
        private readonly DockPanelToolbarController m_controller;
        private readonly FillStack m_row;
        private readonly List<AJutButton> m_buttonViews = new List<AJutButton>();
        private IReadOnlyList<DockPanelToolbarController.Button> m_buttons = Array.Empty<DockPanelToolbarController.Button>();

        // ===========[ Setup/Construction/Teardown ]===========================
        public DockPanelToolbarView ()
        {
            this.BackgroundColorKey = ThemedColorKeys.DockPanelToolbar_Background;
            this.BorderColorKey = ThemedColorKeys.DockPanelToolbar_Border;
            this.BorderThickness = 1.0;

            m_row = new FillStack(NSUserInterfaceLayoutOrientation.Horizontal, spacing: 4.0)
            {
                Padding = new NSEdgeInsets(4, 4, 4, 4),
            };
            m_row.TranslatesAutoresizingMaskIntoConstraints = false;
            this.AddSubview(m_row);
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                m_row.TopAnchor.ConstraintEqualTo(this.TopAnchor),
                m_row.BottomAnchor.ConstraintEqualTo(this.BottomAnchor),
                m_row.LeadingAnchor.ConstraintEqualTo(this.LeadingAnchor),
                m_row.TrailingAnchor.ConstraintEqualTo(this.TrailingAnchor),
            });

            m_controller = new DockPanelToolbarController(this);
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native view whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls: the native view keeps the buttons it has. None of its
        /// managed state survives a dispose, so a call that needs that state can still fail: dispose it only once AppKit
        /// is done with it.
        /// </summary>
        protected DockPanelToolbarView (NativeHandle handle) : base(handle)
        {
        }

        protected override void Dispose (bool disposing)
        {
            if (disposing)
            {
                m_controller.DockingManager = null;
                this.ClearButtonViews();
            }

            base.Dispose(disposing);
        }

        // ===========[ Events ]================================================
        public override void ViewDidMoveToWindow ()
        {
            base.ViewDidMoveToWindow();
            if (this.Window != null)
            {
                m_controller.OnAttached();
            }
            else
            {
                m_controller.OnDetached();
            }
        }

        private void OnButtonViewActivated (object sender, EventArgs e)
        {
            int index = m_buttonViews.IndexOf((AJutButton)sender);
            if (index >= 0 && index < m_buttons.Count)
            {
                m_controller.OnButtonActivated(m_buttons[index]);
            }
        }

        // ===========[ Properties ]============================================
        /// <summary>The docking manager whose panels the buttons add and show</summary>
        public IDockingManager DockingManager
        {
            get => m_controller.DockingManager;
            set => m_controller.DockingManager = value;
        }

        // ===========[ IDockPanelToolbarHost Implementations ]=================
        void IDockPanelToolbarHost.ShowButtons (IReadOnlyList<DockPanelToolbarController.Button> buttons)
        {
            this.ClearButtonViews();
            m_buttons = buttons;
            foreach (DockPanelToolbarController.Button button in buttons)
            {
                AJutButton view = button.IsToggle
                    ? new DockPanelShowHideToggleButton { IsChecked = button.IsChecked }
                    : new DockPanelAddButton();

                view.Title = button.Label;
                view.ToolTip = button.Label;
                view.Activated += this.OnButtonViewActivated;
                m_buttonViews.Add(view);
                m_row.Add(view, alignment: eFillStackCrossAlignment.Center);
            }
        }

        void IDockPanelToolbarHost.RefreshButtonStates ()
        {
            for (int index = 0; index < m_buttonViews.Count && index < m_buttons.Count; ++index)
            {
                if (m_buttonViews[index] is DockPanelShowHideToggleButton toggle)
                {
                    toggle.IsChecked = m_buttons[index].IsChecked;
                }
            }
        }

        // ===========[ Helper Methods ]========================================
        private void ClearButtonViews ()
        {
            foreach (AJutButton view in m_buttonViews)
            {
                view.Activated -= this.OnButtonViewActivated;
            }

            m_buttonViews.Clear();
            m_row.Clear();
            m_buttons = Array.Empty<DockPanelToolbarController.Button>();
        }
    }

    // ===========[ DockPanelAddButton ]=========================================
    // A toolbar button that adds another panel of its type, marked with a small plus at its bottom
    // right corner, the same look as WinUI3's.
    public class DockPanelAddButton : DockPanelToolbarButton
    {
        private const double kPlusFontSize = 9.0;
        private const double kPlusInset = 2.0;

        public DockPanelAddButton ()
        {
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native button whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls. None of its managed state survives a dispose, so a
        /// call that needs that state can still fail: dispose it only once AppKit is done with it.
        /// </summary>
        protected DockPanelAddButton (NativeHandle handle) : base(handle)
        {
        }

        public override void DrawRect (CGRect dirtyRect)
        {
            base.DrawRect(dirtyRect);

            var plus = new NSAttributedString("+", new NSStringAttributes
            {
                Font = NSFont.BoldSystemFontOfSize((nfloat)kPlusFontSize),
                ForegroundColor = ThemedColors.Get(ThemedColorKeys.DockPanelAddButton_PlusOverlayForeground),
            });

            CGSize size = plus.Size;
            CGRect bounds = this.Bounds;
            plus.DrawAtPoint(new CGPoint(
                bounds.Right - size.Width - (nfloat)kPlusInset,
                bounds.Bottom - size.Height - (nfloat)kPlusInset + (nfloat)1
            ));
        }

        // The WinUI3 add button's own keys: the fill and text change pointed at and pressed, and the border holds
        internal override string ThemeKeyFor (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            if (look != eAJutButtonLook.Standard)
            {
                return base.ThemeKeyFor(look, state, isCheckedSet, role);
            }

            switch (role)
            {
                case eButtonSlotRole.Border:
                    return ThemedColorKeys.DockPanelAddButton_NormalBorder;

                case eButtonSlotRole.Foreground:
                    return state == eManagedButtonState.Pressed ? ThemedColorKeys.DockPanelAddButton_PressedForeground : ThemedColorKeys.DockPanelAddButton_NormalForeground;

                default:
                    return state switch
                    {
                        eManagedButtonState.PointerOver => ThemedColorKeys.DockPanelAddButton_PointerOverBackground,
                        eManagedButtonState.Pressed => ThemedColorKeys.DockPanelAddButton_PressedBackground,
                        _ => ThemedColorKeys.DockPanelAddButton_NormalBackground,
                    };
            }
        }
    }

    // ===========[ DockPanelShowHideToggleButton ]==============================
    // A toolbar button that shows or hides the one panel of its type, drawn checked while that
    // panel shows, the same look as WinUI3's.
    //
    // To VoiceOver it is a toggle button read with its on or off state, the way AppKit exposes a
    // stock push-on push-off NSButton: a check box role with the toggle subrole, its value 1 while
    // on. A plain button role has no state, so it read as "button" whether its panel showed or not.
    public class DockPanelShowHideToggleButton : DockPanelToolbarButton
    {
        private bool m_isChecked;

        public DockPanelShowHideToggleButton ()
        {
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native button whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls. None of its managed state survives a dispose, so a
        /// call that needs that state can still fail: dispose it only once AppKit is done with it.
        /// </summary>
        protected DockPanelShowHideToggleButton (NativeHandle handle) : base(handle)
        {
        }

        /// <summary>Whether the button shows as on: its panel is showing. The toolbar sets it; a click asks the panel to show or hide.</summary>
        public bool IsChecked
        {
            get => m_isChecked;
            set
            {
                if (m_isChecked == value)
                {
                    return;
                }

                m_isChecked = value;
                this.NeedsDisplay = true;
                NSAccessibility.PostNotification(this, NSView.ValueChangedNotification);
            }
        }

        public override string AccessibilityRole => NSAccessibilityRoles.CheckBoxRole;
        public override string AccessibilitySubrole => NSAccessibilitySubroles.ToggleSubrole;
        public override NSObject AccessibilityValue => NSNumber.FromInt32(m_isChecked ? 1 : 0);

        // The toolbar sets the check, not a click, so this is an AJutButton that draws a checked set rather than a toggle
        internal override bool IsToggleForLook => true;
        internal override bool IsCheckedForLook => m_isChecked;

        // The WinUI3 show and hide toggle's own keys, checked and not
        internal override string ThemeKeyFor (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            if (look != eAJutButtonLook.Standard)
            {
                return base.ThemeKeyFor(look, state, isCheckedSet, role);
            }

            if (isCheckedSet)
            {
                return (state, role) switch
                {
                    (eManagedButtonState.PointerOver, eButtonSlotRole.Background) => ThemedColorKeys.DockPanelToggleButton_CheckedPointerOverBackground,
                    (eManagedButtonState.PointerOver, eButtonSlotRole.Foreground) => ThemedColorKeys.DockPanelToggleButton_CheckedPointerOverForeground,
                    (eManagedButtonState.PointerOver, _) => ThemedColorKeys.DockPanelToggleButton_CheckedPointerOverBorder,
                    (eManagedButtonState.Pressed, eButtonSlotRole.Background) => ThemedColorKeys.DockPanelToggleButton_CheckedPressedBackground,
                    (eManagedButtonState.Pressed, eButtonSlotRole.Foreground) => ThemedColorKeys.DockPanelToggleButton_CheckedPressedForeground,
                    (eManagedButtonState.Pressed, _) => ThemedColorKeys.DockPanelToggleButton_CheckedPressedBorder,
                    (_, eButtonSlotRole.Background) => ThemedColorKeys.DockPanelToggleButton_CheckedBackground,
                    (_, eButtonSlotRole.Foreground) => ThemedColorKeys.DockPanelToggleButton_CheckedForeground,
                    _ => ThemedColorKeys.DockPanelToggleButton_CheckedBorder,
                };
            }

            switch (role)
            {
                case eButtonSlotRole.Border:
                    return ThemedColorKeys.DockPanelToggleButton_NormalBorder;

                case eButtonSlotRole.Foreground:
                    return state == eManagedButtonState.Pressed ? ThemedColorKeys.DockPanelToggleButton_PressedForeground : ThemedColorKeys.DockPanelToggleButton_NormalForeground;

                default:
                    return state switch
                    {
                        eManagedButtonState.PointerOver => ThemedColorKeys.DockPanelToggleButton_PointerOverBackground,
                        eManagedButtonState.Pressed => ThemedColorKeys.DockPanelToggleButton_PressedBackground,
                        _ => ThemedColorKeys.DockPanelToggleButton_NormalBackground,
                    };
            }
        }
    }

    // ===========[ DockPanelToolbarButton ]=====================================
    // What the two toolbar buttons share: WinUI3's size, padding and corners, at least 28 points
    // square so a short label still makes a comfortable target. Each is an AJutButton that answers
    // its theme keys with the WinUI3 docking toolbar's own.
    public abstract class DockPanelToolbarButton : AJutButton
    {
        private const double kMinimumSize = 28.0;

        protected DockPanelToolbarButton ()
        {
            this.Padding = new NSEdgeInsets(2, 4, 2, 4);
            this.CornerRadius = 3.0;
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native button whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls. None of its managed state survives a dispose, so a
        /// call that needs that state can still fail: dispose it only once AppKit is done with it.
        /// </summary>
        protected DockPanelToolbarButton (NativeHandle handle) : base(handle)
        {
        }

        public override CGSize IntrinsicContentSize
        {
            get
            {
                CGSize size = base.IntrinsicContentSize;
                return new CGSize(
                    (nfloat)Math.Max((double)size.Width, kMinimumSize),
                    (nfloat)Math.Max((double)size.Height, kMinimumSize)
                );
            }
        }
    }
}
