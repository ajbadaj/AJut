namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using System.Linq;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Foundation;
    using ObjCRuntime;
    using UIKit;

    /// <summary>
    /// A button that opens a menu of <see cref="MenuItems"/> when tapped, and shows itself checked while the menu is open,
    /// as WinUI3's PopupMenuButton does: it is an AJutToggleButton whose IsChecked is whether the menu is open, so it takes
    /// every AJut button's slots, IsGhost and accent, and its look is the stock toggle keys (MobileLook.PopupMenuButton's),
    /// which Android's PopupMenuButton draws too. The menu is UIKit's own pull-down menu, built from the items each time it
    /// opens: a separator divides groups, an item with Items of its own opens a submenu, a checkable item shows its check,
    /// and an item's Icon shows beside its text (a UIImage, or path markup as a template image the menu tints). The menu
    /// itself is the system's whether the AJut theme is loaded or not.
    /// </summary>
    public class PopupMenuButton : AJutToggleButton
    {
        // UIMenuElement's preferredImageVisibility (iOS 27), set by name, and its UIMenuElementImageVisibilityVisible value
        private static readonly NSString kPreferredImageVisibilityKey = new NSString("preferredImageVisibility");
        private const nint kMenuImageVisible = 1;

        // An icon's space with nothing in it, for an entry with no icon in a menu where others have one (CreateMenuElements
        //  says why). One image serves every such entry, since it never changes.
        private static readonly UIImage kBlankMenuIcon = CreateBlankMenuIcon();

        private bool m_isOpen;
        private bool m_isSyncingCheck;

        // ===========[ Setup/Construction/Teardown ]===================================
        public PopupMenuButton ()
        {
            this.Setup();
        }

        /// <summary>Used by the runtime when UIKit creates the managed peer for an existing native button.</summary>
        protected PopupMenuButton (NativeHandle handle) : base(handle)
        {
            this.Setup();
        }

        private void Setup ()
        {
            // The menu is the primary action, so a tap opens it rather than flipping the check; the check follows the menu
            this.ChangesSelectionAsPrimaryAction = false;
            this.CornerRadius = MobileLook.PopupMenuButton.CornerRadius;
            this.BorderThickness = MobileLook.PopupMenuButton.BorderThickness;

            UIButtonConfiguration configuration = this.Configuration ?? UIButtonConfiguration.PlainButtonConfiguration;
            configuration.Image = UIImage.GetSystemImage("chevron.down");
            configuration.ImagePlacement = NSDirectionalRectEdge.Trailing;
            configuration.ImagePadding = MobileLook.PopupMenuButton.ChevronSpacing;
            configuration.PreferredSymbolConfigurationForImage = UIImageSymbolConfiguration.Create(MobileLook.PopupMenuButton.ChevronWidth, UIImageSymbolWeight.Semibold);
            float paddingHorizontal = MobileLook.PopupMenuButton.PaddingHorizontal;
            float paddingVertical = MobileLook.PopupMenuButton.PaddingVertical;
            configuration.ContentInsets = new NSDirectionalEdgeInsets(paddingVertical, paddingHorizontal, paddingVertical, paddingHorizontal);
            if (ThemedColors.IsThemeLoaded)
            {
                // The chevron takes its own key in every state, as WinUI3's glyph does. Static, so the native configuration
                //  holds nothing that leads back here. Unthemed it takes the text color, as a system button's does.
                configuration.ImageColorTransformer = static _ => ThemedColors.Get(MobileLook.PopupMenuButton.Chevron) ?? UIColor.Label;
            }

            this.Configuration = configuration;
            this.ShowsMenuAsPrimaryAction = true;
            this.Menu = UIMenu.Create(new UIMenuElement[] { UIDeferredMenuElement.CreateUncached(new MenuProvider(this).Provide) });
        }

        // ===========[ Events ]===================================
        /// <summary>Raised when the menu opens</summary>
        public event EventHandler<EventArgs> FlyoutOpened;

        /// <summary>Raised when the menu closes, whether an item was picked or not</summary>
        public event EventHandler<EventArgs> FlyoutClosed;

        // ===========[ Properties ]===================================
        /// <summary>The button's text, as WinUI3's ButtonContent shows it: the button's own title</summary>
        public string ButtonContent
        {
            get => this.Configuration?.Title;
            set
            {
                UIButtonConfiguration configuration = this.Configuration ?? UIButtonConfiguration.PlainButtonConfiguration;
                configuration.Title = value;
                this.Configuration = configuration;
            }
        }

        /// <summary>The menu's entries, read each time it opens, so a change while it is closed shows the next time</summary>
        public ObservableCollection<PopupMenuItem> MenuItems { get; } = new ObservableCollection<PopupMenuItem>();

        /// <summary>
        /// Whether the menu is open, the same as IsChecked. Setting it false closes the menu. Setting it true opens the menu
        /// on iOS 17.4 and up, with the button in a window; before 17.4 UIKit has no way to open a button's menu from code,
        /// so only a tap does.
        /// </summary>
        public bool IsOpen
        {
            get => m_isOpen;
            set
            {
                if (value == m_isOpen)
                {
                    return;
                }

                if (!value)
                {
                    this.ContextMenuInteraction?.DismissMenu();
                }
                else if ((this.Window != null) && OperatingSystem.IsIOSVersionAtLeast(17, 4))
                {
                    this.PerformPrimaryAction();
                }
            }
        }

        /// <summary>
        /// Checked is the menu being open, so a check from code that cannot open it (before iOS 17.4, or out of a window) is
        /// not taken at all, rather than taken and undone, which would announce two changes for nothing
        /// </summary>
        public override bool Selected
        {
            get => base.Selected;
            set
            {
                if (value && !m_isSyncingCheck && !m_isOpen && !this.CanOpenMenuFromCode)
                {
                    return;
                }

                base.Selected = value;
            }
        }

        private bool CanOpenMenuFromCode => (this.Window != null) && OperatingSystem.IsIOSVersionAtLeast(17, 4);

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// UIKit menu elements for <paramref name="items"/>, the way this button's menu shows them: each group between
        /// separators drawn inline with a divider, an item with Items of its own as a submenu, a checkable item with its
        /// check, an item that cannot be picked disabled, and an item's Icon beside its text. Picking one calls its
        /// <see cref="PopupMenuItem.Invoke"/>. For building any other UIKit menu (a bar button item's, say) from the same
        /// items. The actions hold their items weakly, so that a menu kept natively ties nothing into a cycle: keep the
        /// items, as this button's MenuItems does.
        /// </summary>
        public static UIMenuElement[] CreateMenuElements (IEnumerable<PopupMenuItem> items)
        {
            IReadOnlyList<IReadOnlyList<PopupMenuItem>> groups = PopupMenuItem.GroupBySeparators(items);

            // A menu indents the title of an entry with an image and not of one without (iOS 27 puts the image before the
            //  title), so in a menu where any entry has an icon, an entry with none would sit out of line with the rest.
            //  Each such entry is given a blank image the icon's size, keeping every title in one column, as AppKit's
            //  PopupMenuButton does and Android reserves its icon column. A menu with no icons at all reserves nothing, and
            //  a submenu decides for itself.
            bool reservesIconSpace = groups.Any(group => group.Any(HasIcon));
            if (groups.Count == 1)
            {
                return _ElementsOf(groups[0], reservesIconSpace);
            }

            var elements = new UIMenuElement[groups.Count];
            for (int index = 0; index < groups.Count; ++index)
            {
                elements[index] = UIMenu.Create(string.Empty, null, UIMenuIdentifier.None, UIMenuOptions.DisplayInline, _ElementsOf(groups[index], reservesIconSpace));
            }

            return elements;

            static UIMenuElement[] _ElementsOf (IReadOnlyList<PopupMenuItem> group, bool reservesIconSpace)
            {
                var elements = new UIMenuElement[group.Count];
                for (int index = 0; index < group.Count; ++index)
                {
                    elements[index] = _ElementFor(group[index], reservesIconSpace);
                }

                return elements;
            }

            // A UIMenu has no disabled state, so a disabled item with a submenu shows as a disabled action instead
            static UIMenuElement _ElementFor (PopupMenuItem item, bool reservesIconSpace)
            {
                UIImage icon = CreateMenuIcon(item) ?? (reservesIconSpace ? kBlankMenuIcon : null);
                if (item.HasSubmenu && item.IsEnabled)
                {
                    return ShowsIcon(UIMenu.Create(item.Text, icon, UIMenuIdentifier.None, (UIMenuOptions)0, CreateMenuElements(item.Items)));
                }

                UIAction action = ShowsIcon(UIAction.Create(item.Text, icon, null, new PickTarget(item).Run));
                if (!item.CanInvoke || item.HasSubmenu)
                {
                    action.Attributes = UIMenuElementAttributes.Disabled;
                }

                if (item.IsCheckable)
                {
                    action.State = item.IsChecked ? UIMenuElementState.On : UIMenuElementState.Off;
                }

                return action;
            }
        }

        /// <summary>What the menu shows as it opens: <see cref="MenuItems"/> as they are then, after OnMenuOpening has had its chance to fill them</summary>
        internal UIMenuElement[] ProvideMenuElements ()
        {
            this.OnMenuOpening();
            return CreateMenuElements(this.MenuItems);
        }

        // The menu's interaction tells the button, its delegate, as the menu opens and closes; the check and IsOpen follow it
        public override void WillDisplayMenu (UIContextMenuInteraction interaction, UIContextMenuConfiguration configuration, IUIContextMenuInteractionAnimating animator)
        {
            base.WillDisplayMenu(interaction, configuration, animator);
            m_isOpen = true;
            this.SyncCheck(true);
            this.FlyoutOpened?.Invoke(this, EventArgs.Empty);
        }

        public override void WillEnd (UIContextMenuInteraction interaction, UIContextMenuConfiguration configuration, IUIContextMenuInteractionAnimating animator)
        {
            base.WillEnd(interaction, configuration, animator);
            m_isOpen = false;
            this.SyncCheck(false);
            this.FlyoutClosed?.Invoke(this, EventArgs.Empty);
        }

        // ===========[ Helper Methods ]===================================
        /// <summary>
        /// Runs as the menu is about to be built, before <see cref="MenuItems"/> is read, for a button in the library that
        /// fills its menu as it opens (the toolbar's overflow button)
        /// </summary>
        private protected virtual void OnMenuOpening ()
        {
        }

        // From iOS 27 a menu element has a preferred image visibility, and with the default (Automatic) the platform and
        //  context decide whether its image shows, so in some contexts it is hidden (the UIMenuElement.h comments in the
        //  iOS 27 SDK). An item given an Icon asked for it to show, so its element asks for Visible; one with no icon keeps
        //  Automatic. AppKit's menus hide images under Automatic as a rule from macOS 27, and AppKit's PopupMenuButton asks
        //  the same way. Before iOS 27 there is no such property.
        //
        // The property is set by key-value coding rather than through the typed binding: a library targeting plain
        //  net10.0-ios compiles against the iOS 26.0 bindings, which do not have it, and raising this package's platform
        //  version to 27 would make every app that uses it build with the iOS 27 workload. Key-value coding sets an
        //  Objective-C property by name, boxing the enum's NSInteger in an NSNumber, and the version check keeps it off a
        //  system with no such property. Once the package targets iOS 27 or later, the typed property replaces this.
        private static TElement ShowsIcon<TElement> (TElement element) where TElement : UIMenuElement
        {
            if ((element.Image != null) && OperatingSystem.IsIOSVersionAtLeast(27))
            {
                element.SetValueForKey(NSNumber.FromNInt(kMenuImageVisible), kPreferredImageVisibilityKey);
            }

            return element;
        }

        private static bool HasIcon (PopupMenuItem item) => (item.Icon is UIImage) || ((item.Icon is PathMarkupData path) && !path.Bounds.IsEmpty);

        // A clear square the size a path markup icon is drawn at, as a template so a menu treats it like the icons beside it
        private static UIImage CreateBlankMenuIcon ()
        {
            float size = MobileLook.AJutToolbar.IconSize;
            using var renderer = new UIGraphicsImageRenderer(new CoreGraphics.CGSize(size, size));
            return renderer.CreateImage(_DrawNothing).ImageWithRenderingMode(UIImageRenderingMode.AlwaysTemplate);

            static void _DrawNothing (UIGraphicsImageRendererContext context)
            {
            }
        }

        // An item's icon as its menu entry shows it. A UIImage goes in as it is, and the menu tints it or not by its own
        //  rendering mode, as it does a system symbol. Path markup becomes a template image, so the menu draws it in the
        //  entry's text color for its state, drawn at the touch icon size MobileLook.AJutToolbar gives, so a toolbar's
        //  overflow entries show their icons the size the bar does. Anything else is no icon, and is logged.
        private static UIImage CreateMenuIcon (PopupMenuItem item)
        {
            switch (item.Icon)
            {
                case null:
                    return null;

                case UIImage image:
                    return image;

                case PathMarkupData path:
                    return path.ToTemplateImage(MobileLook.AJutToolbar.IconSize);

                default:
                    Logger.LogError($"PopupMenuButton cannot show a {item.Icon.GetType().Name} as the icon of '{item.Text}': an icon is a UIImage or a PathMarkupData");
                    return null;
            }
        }

        /// <summary>IsChecked set from code opens or closes the menu, so it and IsOpen stay one value</summary>
        internal override void OnIsCheckedChanged ()
        {
            if (!m_isSyncingCheck)
            {
                this.IsOpen = this.IsChecked;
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

        // ===========[ Subclasses/structs ]===================================
        // The deferred element is held by the menu, which the button holds natively, so the provider holds the button
        //  weakly; a strong reference back would tie them into a cycle the GC never breaks
        private sealed class MenuProvider
        {
            private readonly WeakReference<PopupMenuButton> m_owner;

            public MenuProvider (PopupMenuButton owner)
            {
                m_owner = new WeakReference<PopupMenuButton>(owner);
            }

            public void Provide (UIDeferredMenuElementCompletionHandler completion)
            {
                completion(m_owner.TryGetTarget(out PopupMenuButton owner) ? owner.ProvideMenuElements() : Array.Empty<UIMenuElement>());
            }
        }

        // An action's handler holds its item weakly: the button's MenuItems keeps the item, and nothing native should
        private sealed class PickTarget
        {
            private readonly WeakReference<PopupMenuItem> m_item;

            public PickTarget (PopupMenuItem item)
            {
                m_item = new WeakReference<PopupMenuItem>(item);
            }

            public void Run (UIAction action)
            {
                if (m_item.TryGetTarget(out PopupMenuItem item))
                {
                    item.Invoke();
                }
            }
        }
    }
}
