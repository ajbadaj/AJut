namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using AppKit;
    using CoreGraphics;
    using Foundation;
    using ObjCRuntime;
    using eButtonSlotRole = AJut.UX.Controls.ManagedButtonRules.eButtonSlotRole;

    // ===========[ PopupMenuButton ]============================================
    // A button that drops a menu of MenuItems when pressed, and shows itself checked while the menu
    // is open, as WinUI3's PopupMenuButton does: it is an AJutToggleButton whose IsChecked is
    // whether the menu is open, so it takes every AJut button's slots, IsGhost and accent. The
    // menu is AppKit's own NSMenu, built from the items each time it opens: a separator divides
    // groups, an item with Items of its own opens a submenu (as deep as they go), a checkable item
    // shows its check, and an item's Icon shows beside its text: an NSImage at menu icon size, or
    // path markup as a template image, which the menu tints for the item's state. So it is a menu
    // like every other one on the Mac, and only the button takes the AJut look: the ToggleButton
    // keys WinUI3's button takes, through ThemedColorKeys, with macOS control colors when no theme
    // is loaded.
    //
    // The menu opens on the press, as a Mac pull-down button's does, and from there the press is the
    // menu's: holding, dragging to an item and letting go picks it. NSMenu.PopUpMenu runs the menu's
    // own tracking loop and only returns once the menu has closed, so the open look, FlyoutOpened and
    // FlyoutClosed all sit around that one call. Space or Return opens it from the keyboard, and so
    // does VoiceOver's press. Setting IsOpen, or IsChecked, opens it a turn of the run loop later, so
    // the setter does not wait out the menu.
    //
    // Nothing a menu holds leads back to the button: every item's action goes to one static target,
    // and each item finds its PopupMenuItem through a weak reference it carries. Keep the items, as
    // MenuItems does.
    public class PopupMenuButton : AJutToggleButton
    {
        // WinUI3's PART_Button and chevron glyph, as are the corner and padding where they are used
        private const double kBorderThickness = 1.0;
        private const double kCornerRadius = 2.0;
        private const double kChevronSpacing = 4.0;

        /// <summary>The chevron's width; it is half as tall</summary>
        private const double kChevronWidth = 8.0;

        private static readonly MenuPickTarget g_pickTarget = new MenuPickTarget();

        // The size a Mac menu draws its icons
        private const double kMenuIconSize = 16.0;

        // An icon's space with nothing in it, for an entry with no icon in a menu where others have one (CreateMenu says
        //  why). One image serves every such entry, since it never changes.
        private static readonly NSImage kBlankMenuIcon = NSImage.ImageWithSize(new CGSize(kMenuIconSize, kMenuIconSize), false, static _ => true);

        // NSMenuItem's preferredImageVisibility (macOS 27), set by name, and its NSMenuItemImageVisibilityVisible value
        private static readonly NSString kPreferredImageVisibilityKey = new NSString("preferredImageVisibility");
        private const nint kMenuImageVisible = 1;

        private NSMenu m_openMenu;
        private bool m_isOpen;
        private bool m_isSyncingCheck;
        private int m_openRequestRevision;

        // ===========[ Setup/Construction/Teardown ]===========================
        public PopupMenuButton ()
        {
            this.CornerRadius = kCornerRadius;
            this.BorderThickness = kBorderThickness;
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native button whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls; its MenuItems start empty. None of its managed state
        /// survives a dispose, so a call that needs that state can still fail: dispose it only once AppKit is done with it.
        /// </summary>
        protected PopupMenuButton (NativeHandle handle) : base(handle)
        {
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when the menu opens</summary>
        public event EventHandler<EventArgs> FlyoutOpened;

        /// <summary>Raised when the menu closes, whether an item was picked or not</summary>
        public event EventHandler<EventArgs> FlyoutClosed;

        // ===========[ Properties ]============================================
        /// <summary>The button's text, as WinUI3's ButtonContent shows it. The same text as the button's Title.</summary>
        public string ButtonContent
        {
            get => this.Title;
            set => this.Title = value;
        }

        /// <summary>The text's font, and the menu's, the system font at its regular size by default. The same font as TitleFont.</summary>
        public override NSFont Font
        {
            get => this.TitleFont;
            set => this.TitleFont = value;
        }

        /// <summary>The menu's entries, read each time it opens, so a change while it is closed shows the next time</summary>
        public ObservableCollection<PopupMenuItem> MenuItems { get; } = new ObservableCollection<PopupMenuItem>();

        /// <summary>
        /// Whether the menu is open, the same as IsChecked. Setting it false closes the menu. Setting it true opens the menu
        /// a turn of the run loop later, if the button is enabled and in a window then.
        /// </summary>
        public bool IsOpen
        {
            get => m_isOpen;
            set
            {
                // A new request replaces one still waiting, so false right after true opens nothing
                ++m_openRequestRevision;
                if (!value)
                {
                    // The menu's tracking loop returns once it has closed, and the check follows it there
                    m_openMenu?.CancelTracking();
                    return;
                }

                if (m_isOpen)
                {
                    return;
                }

                // The menu's tracking loop holds whatever opens it until the menu closes, so code that sets IsOpen gets on
                // with its own work first, and the menu opens on the next turn. A weak reference and the revision, not the
                // button, ride along, so a button dropped in the meantime is not kept for it.
                int revision = m_openRequestRevision;
                var owner = new WeakReference<PopupMenuButton>(this);
                NSApplication.SharedApplication.BeginInvokeOnMainThread(() =>
                {
                    if (owner.TryGetTarget(out PopupMenuButton button) && (button.m_openRequestRevision == revision))
                    {
                        button.OpenMenu();
                    }

                    // A request that could not open (disabled, or out of a window by then) leaves the check as the menu is
                    if (owner.TryGetTarget(out PopupMenuButton stillThere))
                    {
                        stillThere.SyncCheck(stillThere.m_isOpen);
                    }
                });
            }
        }

        public override string AccessibilityRole => NSAccessibilityRoles.MenuButtonRole;
        public override string AccessibilitySubrole => null;
        public override NSObject AccessibilityValue => null;

        public override CGSize IntrinsicContentSize
        {
            get
            {
                const double kPaddingHorizontal = 6.0;
                const double kPaddingVertical = 4.0;

                string text = this.Title;
                double titleWidth = (text.Length > 0) ? Math.Ceiling((double)this.MakeText(NSColor.Black).Size.Width) + kChevronSpacing : 0.0;
                return new CGSize(
                    (nfloat)(titleWidth + kChevronWidth + (2.0 * (kPaddingHorizontal + this.BorderThickness))),
                    (nfloat)(this.LineHeight() + (2.0 * (kPaddingVertical + this.BorderThickness)))
                );
            }
        }

        // ===========[ Public Interface Methods ]==============================
        /// <summary>
        /// An NSMenu for <paramref name="items"/>, the way this button's menu shows them: each group between separators with
        /// a separator line between it and the next, an item with Items of its own as a submenu, a checkable item with its
        /// check, and an item that cannot be picked disabled. Picking one calls its <see cref="PopupMenuItem.Invoke"/>. For
        /// building any other AppKit menu (a toolbar item's, a context menu) from the same items. An item's Icon shows beside
        /// its text: an NSImage at menu icon size, or path markup as a template image the menu tints; where any entry has an
        /// icon, one without keeps an icon's space, so every entry's text lines up. The menu items hold
        /// their PopupMenuItems weakly, so a menu kept somewhere ties nothing into a cycle: keep the items yourself.
        /// </summary>
        public static NSMenu CreateMenu (IEnumerable<PopupMenuItem> items)
        {
            // AutoEnablesItems would enable each item by asking its target, and every item here shares one target, so
            // each item's own enabled state is set instead
            var menu = new NSMenu { AutoEnablesItems = false };
            IReadOnlyList<IReadOnlyList<PopupMenuItem>> groups = PopupMenuItem.GroupBySeparators(items);

            // A Mac menu indents the text of an entry with an image and not of one without, so in a menu where any entry has
            //  an icon, an entry with none would sit out of line with the rest. Each such entry is given a blank image the
            //  icon's size, which keeps every entry's text in one column, the way Android reserves its icon column. A menu
            //  with no icons at all reserves nothing, and a submenu decides for itself.
            bool reservesIconSpace = groups.Any(group => group.Any(HasIcon));
            for (int groupIndex = 0; groupIndex < groups.Count; ++groupIndex)
            {
                if (groupIndex > 0)
                {
                    menu.AddItem(NSMenuItem.SeparatorItem);
                }

                foreach (PopupMenuItem item in groups[groupIndex])
                {
                    menu.AddItem(CreateMenuItem(item, reservesIconSpace));
                }
            }

            return menu;
        }

        /// <summary>Opens the menu, as a click does</summary>
        public override void PerformClick (NSObject sender)
        {
            this.OpenMenu();
        }

        /// <summary>VoiceOver's press opens the menu a turn later, so VoiceOver is not kept waiting while the menu is open</summary>
        public override bool AccessibilityPerformPress () => this.OpenMenuFromAccessibility();

        /// <summary>VoiceOver's show menu, the action a menu button is expected to have, opens it the same way</summary>
        public override bool AccessibilityPerformShowMenu () => this.OpenMenuFromAccessibility();

        // The menu opens on the press and takes the mouse from there, so the release and any drag between belong to it.
        //  Nothing is passed to ManagedButton, which would track the press as a click and flip the check.
        public override void MouseDown (NSEvent theEvent)
        {
            this.OpenMenu();
        }

        public override void MouseDragged (NSEvent theEvent)
        {
        }

        public override void MouseUp (NSEvent theEvent)
        {
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>The text and the chevron after it, centered together, as WinUI3's button centers its content</summary>
        internal override void DrawContent (CGRect bounds, NSColor foreground)
        {
            const double kChevronThickness = 1.5;

            string text = this.Title;
            NSAttributedString title = (text.Length > 0) ? this.MakeText(foreground) : null;
            double titleWidth = (title != null) ? Math.Ceiling((double)title.Size.Width) : 0.0;
            double contentWidth = titleWidth + ((title != null) ? kChevronSpacing : 0.0) + kChevronWidth;
            double left = ((double)bounds.Width - contentWidth) / 2.0;
            double centerY = (double)bounds.Height / 2.0;
            if (title != null)
            {
                title.DrawAtPoint(new CGPoint(left, centerY - ((double)title.Size.Height / 2.0)));
            }

            // A downward chevron. This view is flipped, so a smaller y is higher up.
            double chevronLeft = left + contentWidth - kChevronWidth;
            double chevronHalfHeight = kChevronWidth / 4.0;
            var chevron = new NSBezierPath
            {
                LineWidth = (nfloat)kChevronThickness,
                LineCapStyle = NSLineCapStyle.Round,
                LineJoinStyle = NSLineJoinStyle.Round,
            };
            chevron.MoveTo(new CGPoint(chevronLeft, centerY - chevronHalfHeight));
            chevron.LineTo(new CGPoint(chevronLeft + (kChevronWidth / 2.0), centerY + chevronHalfHeight));
            chevron.LineTo(new CGPoint(chevronLeft + kChevronWidth, centerY - chevronHalfHeight));
            ThemedColors.Get(ThemedColorKeys.PopupMenuButton_Chevron).SetStroke();
            chevron.Stroke();
        }

        /// <summary>
        /// The PopupMenuButton keys, which alias the ToggleButton keys WinUI3's button takes. Open is the checked set. The
        /// menu takes the press as it opens, so pressed draws as pointer over, the look it showed a moment before. A
        /// symbol colored or custom shaped one takes the family's keys.
        /// </summary>
        internal override string ThemeKeyFor (eAJutButtonLook look, eManagedButtonState state, bool isCheckedSet, eButtonSlotRole role)
        {
            if (look != eAJutButtonLook.Standard)
            {
                return base.ThemeKeyFor(look, state, isCheckedSet, role);
            }

            if (state == eManagedButtonState.Disabled)
            {
                return role switch
                {
                    eButtonSlotRole.Background => ThemedColorKeys.PopupMenuButton_DisabledBackground,
                    eButtonSlotRole.Foreground => ThemedColorKeys.PopupMenuButton_DisabledForeground,
                    _ => ThemedColorKeys.PopupMenuButton_DisabledBorder,
                };
            }

            if (isCheckedSet)
            {
                return role switch
                {
                    eButtonSlotRole.Background => ThemedColorKeys.PopupMenuButton_OpenBackground,
                    eButtonSlotRole.Foreground => ThemedColorKeys.PopupMenuButton_OpenForeground,
                    _ => ThemedColorKeys.PopupMenuButton_OpenBorder,
                };
            }

            if (state == eManagedButtonState.Normal)
            {
                return role switch
                {
                    eButtonSlotRole.Background => ThemedColorKeys.PopupMenuButton_NormalBackground,
                    eButtonSlotRole.Foreground => ThemedColorKeys.PopupMenuButton_NormalForeground,
                    _ => ThemedColorKeys.PopupMenuButton_NormalBorder,
                };
            }

            return role switch
            {
                eButtonSlotRole.Background => ThemedColorKeys.PopupMenuButton_PointerOverBackground,
                eButtonSlotRole.Foreground => ThemedColorKeys.PopupMenuButton_PointerOverForeground,
                _ => ThemedColorKeys.PopupMenuButton_PointerOverBorder,
            };
        }

        /// <summary>IsChecked set from code opens or closes the menu, so it and IsOpen stay one value</summary>
        internal override void OnIsCheckedChanged ()
        {
            if (!m_isSyncingCheck)
            {
                this.IsOpen = this.IsChecked;
            }
        }

        /// <summary>
        /// Runs as the menu is about to be built, before <see cref="MenuItems"/> is read, for a button in the library that
        /// fills its menu as it opens (the toolbar's overflow button)
        /// </summary>
        private protected virtual void OnMenuOpening ()
        {
        }

        private static bool HasIcon (PopupMenuItem item) => (item.Icon is NSImage) || ((item.Icon is PathMarkupData path) && !path.Bounds.IsEmpty);

        private static NSMenuItem CreateMenuItem (PopupMenuItem item, bool reservesIconSpace)
        {
            var menuItem = new NSMenuItem(item.Text ?? String.Empty);
            menuItem.Image = CreateMenuIcon(item) ?? (reservesIconSpace ? kBlankMenuIcon : null);

            // From macOS 27, AppKit decides whether a menu item's image shows, and with the default visibility (Automatic)
            //  it typically hides it, so a menu built from items with icons came out as a plain list of text. An item given
            //  an Icon asked for it to show, so it asks for Visible, which AppKit may still override in some cases (the
            //  NSMenuItem.h comments in the macOS 27 SDK). An item with no icon keeps Automatic, leaving the system's choice
            //  alone. Before macOS 27 there is no such property, and images always show.
            //
            // The property is set by key-value coding rather than through NSMenuItem.PreferredImageVisibility: a library
            //  targeting plain net10.0-macos compiles against the macOS 26.0 bindings, which do not have it, and raising
            //  this package's platform version to 27 would make every app that uses it build with the macOS 27 workload.
            //  Key-value coding sets an Objective-C property by name, boxing the enum's NSInteger in an NSNumber, and the
            //  version check keeps it off a system with no such property. Once the package targets macOS 27 or later, the
            //  typed property replaces this.
            if ((menuItem.Image != null) && OperatingSystem.IsMacOSVersionAtLeast(27))
            {
                menuItem.SetValueForKey(NSNumber.FromNInt(kMenuImageVisible), kPreferredImageVisibilityKey);
            }

            // A Mac menu can show a disabled submenu, which then does not open
            if (item.HasSubmenu)
            {
                menuItem.Submenu = CreateMenu(item.Items);
                menuItem.Enabled = item.IsEnabled;
                return menuItem;
            }

            menuItem.Target = g_pickTarget;
            menuItem.Action = MenuPickTarget.kPickSelector;
            menuItem.RepresentedObject = new ItemReference(item);
            menuItem.Enabled = item.CanInvoke;
            if (item.IsCheckable)
            {
                menuItem.State = item.IsChecked ? NSCellStateValue.On : NSCellStateValue.Off;
            }

            return menuItem;
        }

        // An item's icon as its menu item shows it, at the size a Mac menu draws its icons. An NSImage is drawn through a
        //  copy, since setting Size on the image itself would resize it wherever else it shows (a hidden toolbar item's
        //  icon is the same image); a template image stays a template, so the menu tints it. Path markup becomes a template
        //  image, so the menu draws it in the item's text color for its state, highlighted and disabled included. Anything
        //  else is no icon, and is logged.
        private static NSImage CreateMenuIcon (PopupMenuItem item)
        {
            switch (item.Icon)
            {
                case null:
                    return null;

                case NSImage image:
                    var copy = (NSImage)image.Copy();
                    CGSize size = image.Size;
                    double scale = ((size.Width > 0) && (size.Height > 0))
                        ? Math.Min(kMenuIconSize / (double)size.Width, kMenuIconSize / (double)size.Height)
                        : 1.0;
                    copy.Size = ((size.Width > 0) && (size.Height > 0))
                        ? new CGSize((double)size.Width * scale, (double)size.Height * scale)
                        : new CGSize(kMenuIconSize, kMenuIconSize);
                    return copy;

                case PathMarkupData path when !path.Bounds.IsEmpty:
                    return CreateTemplateImage(path, kMenuIconSize);

                default:
                    Logger.LogError($"PopupMenuButton cannot show a {item.Icon.GetType().Name} as the icon of '{item.Text}': an icon is an NSImage or a PathMarkupData");
                    return null;
            }
        }

        // Path markup fitted uniformly into a square and filled in black, since a template image is only its alpha. The
        //  drawing handler holds the fitted path, never the markup's owner, and draws flipped, so y-down path data draws the
        //  right way up.
        private static NSImage CreateTemplateImage (PathMarkupData path, double size)
        {
            PathFit fit = PathFit.Compute(path.Bounds, size, size, ePathStretch.Uniform);
            NSBezierPath fitted = path.ToBezierPath(fit);
            NSImage image = NSImage.ImageWithSize(new CGSize(size, size), true, _Draw);
            image.Template = true;
            return image;

            bool _Draw (CGRect rect)
            {
                NSColor.Black.SetFill();
                fitted.Fill();
                return true;
            }
        }

        private void OpenMenu ()
        {
            const double kMenuGap = 2.0;

            if (m_isOpen || !this.Enabled || (this.Window == null))
            {
                return;
            }

            this.OnMenuOpening();

            // At least as wide as the button, as a Mac pull-down menu is
            NSMenu menu = CreateMenu(this.MenuItems);
            menu.MinimumWidth = this.Bounds.Width;
            menu.Font = this.TitleFont;

            m_openMenu = menu;
            this.SetOpen(true);
            try
            {
                this.FlyoutOpened?.Invoke(this, EventArgs.Empty);

                // With no item to line up, the menu's top left corner goes at the point, which is just under the button's
                //  bottom left in this flipped view. It returns once the menu has closed.
                menu.PopUpMenu(null, new CGPoint(0, (double)this.Bounds.Height + kMenuGap), this);
            }
            finally
            {
                // Closed whatever happened in between, so a FlyoutOpened handler that throws cannot leave it drawn open
                m_openMenu = null;
                this.SetOpen(false);
            }

            // The menu had the mouse, so the button heard nothing of the pointer coming or going while it was open
            this.RefreshPointerOver();
            this.FlyoutClosed?.Invoke(this, EventArgs.Empty);
        }

        private bool OpenMenuFromAccessibility ()
        {
            if (!this.Enabled)
            {
                return false;
            }

            this.IsOpen = true;
            return true;
        }

        private void SetOpen (bool isOpen)
        {
            m_isOpen = isOpen;
            this.SyncCheck(isOpen);
            this.NeedsDisplay = true;

            // The menu's tracking loop is about to run, so the open look is drawn now rather than whenever AppKit next
            //  gets to it
            if (isOpen)
            {
                this.DisplayIfNeeded();
            }
        }

        // The check follows the menu, without the check's own change asking the menu to open or close again
        private void SyncCheck (bool isOpen)
        {
            m_isSyncingCheck = true;
            try
            {
                this.IsChecked = isOpen;
            }
            finally
            {
                m_isSyncingCheck = false;
            }
        }

        private double LineHeight ()
        {
            NSFont font = this.TitleFont;
            return Math.Ceiling((double)(font.Ascender - font.Descender + font.Leading));
        }

        private NSAttributedString MakeText (NSColor foreground)
        {
            return new NSAttributedString(this.Title, new NSStringAttributes { Font = this.TitleFont, ForegroundColor = foreground });
        }

        // ===========[ Subclasses/structs ]====================================
        // The one target every menu item's action goes to. It holds nothing, and lives as long as the app, so a menu item,
        //  which holds its target weakly, always finds it.
        private sealed class MenuPickTarget : NSObject
        {
            public static readonly Selector kPickSelector = new Selector("ajutPickPopupMenuItem:");

            public MenuPickTarget ()
            {
            }

            // For a peer the runtime makes over an existing native target
            private MenuPickTarget (NativeHandle handle) : base(handle)
            {
            }

            // AppKit sends a picked item's action from inside the menu's tracking loop, before the menu has closed. The pick
            //  waits a turn, so it runs once the menu is gone: a pick that opens a modal panel or alert then does not leave
            //  the button drawn open under it, and FlyoutClosed comes first. Only a weak reference rides along.
            [Export("ajutPickPopupMenuItem:")]
            public void Pick (NSMenuItem sender)
            {
                if (!(sender.RepresentedObject is ItemReference reference) || !reference.TryGetItem(out PopupMenuItem item))
                {
                    return;
                }

                var picked = new WeakReference<PopupMenuItem>(item);
                NSApplication.SharedApplication.BeginInvokeOnMainThread(() =>
                {
                    if (picked.TryGetTarget(out PopupMenuItem pickedItem))
                    {
                        pickedItem.Invoke();
                    }
                });
            }
        }

        // What a menu item carries to find its PopupMenuItem. The menu item retains it, so it holds the item weakly: the
        //  button's MenuItems keeps the item, and nothing native should.
        private sealed class ItemReference : NSObject
        {
            private readonly WeakReference<PopupMenuItem> m_item;

            public ItemReference (PopupMenuItem item)
            {
                m_item = new WeakReference<PopupMenuItem>(item);
            }

            // For a peer the runtime makes over an existing native reference, which then leads to no item
            private ItemReference (NativeHandle handle) : base(handle)
            {
                m_item = new WeakReference<PopupMenuItem>(null);
            }

            public bool TryGetItem (out PopupMenuItem item) => m_item.TryGetTarget(out item);
        }
    }
}
