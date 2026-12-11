namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Content.Res;
    using Android.Graphics;
    using Android.Graphics.Drawables;
    using Android.Runtime;
    using Android.Util;
    using Android.Views;
    using Android.Widget;
    using AndroidPath = Android.Graphics.Path;

    /// <summary>
    /// A button that opens a menu of <see cref="MenuItems"/> when tapped, as WinUI3's PopupMenuButton does. It is an
    /// <see cref="AJutToggleButton"/>, checked while its menu is open: a tap opens the menu (or closes it), and Checked
    /// follows it. The menu is the SDK's PopupMenu, built from the items each time it opens: a separator divides groups, an
    /// item with Items of its own opens a submenu, a checkable item shows its check, and an item's Icon shows beside its
    /// text from Android 10 (API 29) on: a Drawable as it is, or path markup filled in the menu's text color. Every slot
    /// left unset takes MobileLook.PopupMenuButton's look, which UIKit's PopupMenuButton draws too, from the AJut palette
    /// with the theme loaded and its literal light and dark colors without it; the slots, IsGhost and the accent work as on
    /// any AJut toggle. The menu itself is the platform's.
    /// </summary>
    [Register("ajut.ux.controls.PopupMenuButton")]
    public class PopupMenuButton : AJutToggleButton
    {
        // With the AJut theme loaded each key resolves through the palette; the literals are the unthemed look
        private static readonly ThemedColor kFill = ThemedColor.FromArgb(MobileLook.PopupMenuButton.Fill, 0xFFFBFBFB, 0xFF2D2D2D);
        private static readonly ThemedColor kPointerOverFill = ThemedColor.FromArgb(MobileLook.PopupMenuButton.PointerOverFill, 0xFFF6F6F6, 0xFF323232);
        private static readonly ThemedColor kOpenPointerOverFill = ThemedColor.FromArgb(MobileLook.PopupMenuButton.OpenPointerOverFill, 0xFF1975C5, 0xFF47B1E8);
        private static readonly ThemedColor kPointerOverText = ThemedColor.FromArgb(MobileLook.PopupMenuButton.PointerOverText, 0xE4000000, 0xFFFFFFFF);
        private static readonly ThemedColor kOpenPointerOverText = ThemedColor.FromArgb(MobileLook.PopupMenuButton.OpenPointerOverText, 0xFFFFFFFF, 0xFF000000);
        private static readonly ThemedColor kPointerOverBorder = ThemedColor.FromArgb(MobileLook.PopupMenuButton.PointerOverBorder, 0x0F000000, 0x17FFFFFF);
        private static readonly ThemedColor kOpenPointerOverBorder = ThemedColor.FromArgb(MobileLook.PopupMenuButton.OpenPointerOverBorder, 0x00000000, 0x00000000);
        private static readonly ThemedColor kPressedFill = ThemedColor.FromArgb(MobileLook.PopupMenuButton.PressedFill, 0xFFF0F0F0, 0xFF242424);
        private static readonly ThemedColor kDisabledFill = ThemedColor.FromArgb(MobileLook.PopupMenuButton.DisabledFill, 0xFFF5F5F5, 0xFF2A2A2A);
        private static readonly ThemedColor kOpenFill = ThemedColor.FromArgb(MobileLook.PopupMenuButton.OpenFill, 0xFF0067C0, 0xFF4CC2FF);
        private static readonly ThemedColor kOpenPressedFill = ThemedColor.FromArgb(MobileLook.PopupMenuButton.OpenPressedFill, 0xFF1975C5, 0xFF42A7DC);
        private static readonly ThemedColor kText = ThemedColor.FromArgb(MobileLook.PopupMenuButton.Text, 0xE4000000, 0xFFFFFFFF);
        private static readonly ThemedColor kPressedText = ThemedColor.FromArgb(MobileLook.PopupMenuButton.PressedText, 0x9E000000, 0xC5FFFFFF);
        private static readonly ThemedColor kDisabledText = ThemedColor.FromArgb(MobileLook.PopupMenuButton.DisabledText, 0x5C000000, 0x5DFFFFFF);
        private static readonly ThemedColor kOpenText = ThemedColor.FromArgb(MobileLook.PopupMenuButton.OpenText, 0xFFFFFFFF, 0xFF000000);
        private static readonly ThemedColor kOpenPressedText = ThemedColor.FromArgb(MobileLook.PopupMenuButton.OpenPressedText, 0xB3FFFFFF, 0x80000000);
        private static readonly ThemedColor kBorder = ThemedColor.FromArgb(MobileLook.PopupMenuButton.Border, 0x0F000000, 0x17FFFFFF);
        private static readonly ThemedColor kPressedBorder = ThemedColor.FromArgb(MobileLook.PopupMenuButton.PressedBorder, 0x0F000000, 0x17FFFFFF);
        private static readonly ThemedColor kDisabledBorder = ThemedColor.FromArgb(MobileLook.PopupMenuButton.DisabledBorder, 0x0F000000, 0x17FFFFFF);
        private static readonly ThemedColor kOpenBorder = ThemedColor.FromArgb(MobileLook.PopupMenuButton.OpenBorder, 0x00000000, 0x00000000);
        private static readonly ThemedColor kOpenPressedBorder = ThemedColor.FromArgb(MobileLook.PopupMenuButton.OpenPressedBorder, 0x00000000, 0x00000000);
        private static readonly ThemedColor kChevron = ThemedColor.FromArgb(MobileLook.PopupMenuButton.Chevron, 0xE4000000, 0xFFFFFFFF);

        private readonly List<PopupMenuItem> m_shownItems = new List<PopupMenuItem>();
        private PopupMenu? m_shownMenu;
        private bool m_isSyncingChecked;
        private int m_nextGroupId;

        // ===========[ Setup/Construction/Teardown ]===================================
        public PopupMenuButton (Context context) : base(context)
        {
            this.Initialize(context);
        }

        public PopupMenuButton (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
            this.Initialize(context);
        }

        public PopupMenuButton (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
            this.Initialize(context);
        }

        protected PopupMenuButton (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
        }

        protected override void OnDetachedFromWindow ()
        {
            // A menu left showing from a view that has left its window would hold that window
            m_shownMenu?.Dismiss();
            base.OnDetachedFromWindow();
        }

        // ===========[ Events ]===================================
        /// <summary>Raised when the menu opens, by a tap or by <see cref="IsOpen"/></summary>
        public event EventHandler<EventArgs>? FlyoutOpened;

        /// <summary>Raised when the menu closes, whether an item was picked or not</summary>
        public event EventHandler<EventArgs>? FlyoutClosed;

        // ===========[ Properties ]===================================
        /// <summary>The button's text, as WinUI3's ButtonContent shows it. The same as Text.</summary>
        public string? ButtonContent
        {
            get => this.Text;
            set => this.Text = value;
        }

        /// <summary>The menu's entries, read each time it opens, so a change while it is closed shows the next time</summary>
        public ObservableCollection<PopupMenuItem> MenuItems { get; } = new ObservableCollection<PopupMenuItem>();

        /// <summary>
        /// Whether the menu is open, which Checked follows. Setting it opens or closes the menu; opening needs the button to
        /// be in a window, and does nothing until it is.
        /// </summary>
        public bool IsOpen
        {
            get => m_shownMenu != null;
            set
            {
                if (value)
                {
                    this.ShowMenu();
                }
                else
                {
                    m_shownMenu?.Dismiss();
                }
            }
        }

        /// <summary>
        /// Whether the menu is open: the same as <see cref="IsOpen"/>, so checking the button from code, or android:checked,
        /// opens the menu, and unchecking it closes it. Like IsOpen, opening needs the button to be in a window, so a
        /// button checked before it is in one stays unchecked.
        /// </summary>
        public override bool Checked
        {
            get => base.Checked;
            set
            {
                // The menu sets the check itself as it opens and closes; anything else asks the menu
                if (m_isSyncingChecked)
                {
                    base.Checked = value;
                }
                else if (value)
                {
                    this.ShowMenu();
                }
                else
                {
                    m_shownMenu?.Dismiss();
                }
            }
        }

        /// <summary>The menu while it is open, for anything this button does not surface, or null when it is closed</summary>
        public PopupMenu? ShownMenu => m_shownMenu;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>A tap opens the menu, or closes it when it is open; Checked follows the menu rather than flipping on its own</summary>
        public override void Toggle ()
        {
            if (m_shownMenu != null)
            {
                m_shownMenu.Dismiss();
            }
            else
            {
                this.ShowMenu();
            }
        }

        // The look of each state, closed and open (checked), with disabled winning over open as it always has
        protected override ThemedColor? GetOwnThemeDefault (eManagedButtonState state, bool isCheckedSet, ManagedButtonRules.eButtonSlotRole role)
        {
            bool isOpen = isCheckedSet && (state != eManagedButtonState.Disabled);
            FaceColors face = state switch
            {
                eManagedButtonState.Disabled => new FaceColors(kDisabledFill, kDisabledText, kDisabledBorder),
                eManagedButtonState.Pressed => isOpen ? new FaceColors(kOpenPressedFill, kOpenPressedText, kOpenPressedBorder) : new FaceColors(kPressedFill, kPressedText, kPressedBorder),
                eManagedButtonState.PointerOver => isOpen ? new FaceColors(kOpenPointerOverFill, kOpenPointerOverText, kOpenPointerOverBorder) : new FaceColors(kPointerOverFill, kPointerOverText, kPointerOverBorder),
                _ => isOpen ? new FaceColors(kOpenFill, kOpenText, kOpenBorder) : new FaceColors(kFill, kText, kBorder),
            };

            return role switch
            {
                ManagedButtonRules.eButtonSlotRole.Background => face.Fill,
                ManagedButtonRules.eButtonSlotRole.Foreground => face.Text,
                _ => face.Border,
            };
        }

        /// <summary>
        /// Called as the menu opens, before it is built from <see cref="MenuItems"/>, for a button in this library that
        /// fills its items at that moment (AJutToolbar's overflow button lists whatever is hidden when it opens)
        /// </summary>
        private protected virtual void OnMenuOpening ()
        {
        }

        // ===========[ Helper Methods ]===================================
        private void Initialize (Context context)
        {
            // WinUI3's button does not shout its text, and the touch target keeps the platform's minimum height
            float density = context.Resources?.DisplayMetrics?.Density ?? 1f;
            this.CornerRadius = MobileLook.PopupMenuButton.CornerRadius * density;
            this.BorderThickness = (int)Math.Max(1f, MobileLook.PopupMenuButton.BorderThickness * density);
            this.SetAllCaps(false);
            int paddingHorizontal = (int)(MobileLook.PopupMenuButton.PaddingHorizontal * density);
            int paddingVertical = (int)(MobileLook.PopupMenuButton.PaddingVertical * density);
            this.SetPaddingRelative(paddingHorizontal, paddingVertical, paddingHorizontal, paddingVertical);

            Color chevronColor = ThemeColors.Resolve(context, kChevron).ToAndroidColor();
            int chevronWidth = (int)(MobileLook.PopupMenuButton.ChevronWidth * density);
            var chevron = new ChevronDrawable(chevronColor, MobileLook.PopupMenuButton.ChevronThickness * density);
            chevron.SetBounds(0, 0, chevronWidth, chevronWidth / 2);
            this.SetCompoundDrawablesRelative(null, null, chevron, null);
            this.CompoundDrawablePadding = (int)(MobileLook.PopupMenuButton.ChevronSpacing * density);
        }

        private void ShowMenu ()
        {
            if ((m_shownMenu != null) || !this.IsAttachedToWindow)
            {
                return;
            }

            this.OnMenuOpening();
            var menu = new PopupMenu(this.Context!, this);
            m_shownItems.Clear();
            m_nextGroupId = 0;
            this.AddItems(menu.Menu!, this.MenuItems, isInSubmenu: false, this.ResolveMenuTextColors());

            // A popup menu hides its icons unless told to show them, and showing them saves room for one beside every
            //  entry, so only a menu with an icon in it shows them. A submenu decides for itself the same way.
            if (OperatingSystem.IsAndroidVersionAtLeast(29))
            {
                menu.SetForceShowIcon(HasAnyIcon(menu.Menu!));
            }

            menu.MenuItemClick += this.OnMenuItemClick;
            menu.DismissEvent += this.OnMenuDismissed;
            m_shownMenu = menu;
            this.SyncChecked(true);
            menu.Show();
            this.FlyoutOpened?.Invoke(this, EventArgs.Empty);
        }

        // Each run of items between separators is a group, with the platform's divider between groups (Android 9 and up
        //  draws them). An item's id is its place in the shown list, plus one, since 0 is no id.
        private void AddItems (IMenu menu, IEnumerable<PopupMenuItem> items, bool isInSubmenu, ColorStateList? textColors)
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(28))
            {
                menu.SetGroupDividerEnabled(true);
            }

            foreach (IReadOnlyList<PopupMenuItem> group in PopupMenuItem.GroupBySeparators(items))
            {
                int groupId = ++m_nextGroupId;
                foreach (PopupMenuItem item in group)
                {
                    m_shownItems.Add(item);
                    int id = m_shownItems.Count;
                    if (item.HasSubmenu && !isInSubmenu)
                    {
                        ISubMenu submenu = menu.AddSubMenu(groupId, id, id, item.Text)!;
                        submenu.Item!.SetEnabled(item.IsEnabled);
                        submenu.Item.SetIcon(this.CreateMenuIcon(item, item.IsEnabled, textColors));
                        this.AddItems(submenu, item.Items, isInSubmenu: true, textColors);
                    }
                    else if (item.HasSubmenu)
                    {
                        // Android menus go one submenu deep, so a submenu inside a submenu shows its title, then its items
                        //  as a group of their own
                        IMenuItem title = menu.Add(groupId, id, id, item.Text)!;
                        title.SetEnabled(false);
                        title.SetIcon(this.CreateMenuIcon(item, isEnabled: false, textColors));
                        this.AddItems(menu, item.Items, isInSubmenu: true, textColors);
                    }
                    else
                    {
                        IMenuItem entry = menu.Add(groupId, id, id, item.Text)!;
                        entry.SetEnabled(item.CanInvoke);
                        entry.SetIcon(this.CreateMenuIcon(item, item.CanInvoke, textColors));
                        if (item.IsCheckable)
                        {
                            entry.SetCheckable(true);
                            entry.SetChecked(item.IsChecked);
                        }
                    }
                }
            }
        }

        // An item's icon as its menu entry shows it: a Drawable, or path markup filled in the menu's text color for the
        //  item's enabled state, since the menu does not dim an icon it is given. Anything else is no icon, and is logged.
        private Drawable? CreateMenuIcon (PopupMenuItem item, bool isEnabled, ColorStateList? textColors)
        {
            const float kMenuIconSize = 24f;

            if (item.Icon == null)
            {
                return null;
            }

            int size = (int)Math.Round(kMenuIconSize * (this.Resources?.DisplayMetrics?.Density ?? 1f));
            switch (item.Icon)
            {
                case Drawable image:
                    return MenuIconDrawable.ForImage(image, size, this.Resources);

                case PathMarkupData path:
                    int[] state = isEnabled ? new[] { Android.Resource.Attribute.StateEnabled } : Array.Empty<int>();
                    int color = textColors?.GetColorForState(state, new Color(textColors.DefaultColor)) ?? this.CurrentTextColor;
                    return MenuIconDrawable.ForPath(path, new Color(color), size);

                default:
                    Logger.LogError($"PopupMenuButton cannot show a {item.Icon.GetType().Name} as the icon of '{item.Text}': an icon is a Drawable or a PathMarkupData");
                    return null;
            }
        }

        // The text color the platform's menu draws its entries in, as a list by state, or null where the theme has none
        private ColorStateList? ResolveMenuTextColors ()
        {
            Context? context = this.Context;
            using var value = new TypedValue();
            if ((context?.Theme == null) || !context.Theme.ResolveAttribute(Android.Resource.Attribute.TextColorPrimary, value, true))
            {
                return null;
            }

            return value.ResourceId != 0
                ? context.GetColorStateList(value.ResourceId)
                : ColorStateList.ValueOf(new Color(value.Data));
        }

        private static bool HasAnyIcon (IMenu menu)
        {
            for (int index = 0; index < menu.Size(); ++index)
            {
                if (menu.GetItem(index)?.Icon != null)
                {
                    return true;
                }
            }

            return false;
        }

        // Checked follows the menu; the guard lets this one write through the setter without asking the menu again
        private void SyncChecked (bool isOpen)
        {
            m_isSyncingChecked = true;
            try
            {
                this.Checked = isOpen;
            }
            finally
            {
                m_isSyncingChecked = false;
            }
        }

        private void OnMenuItemClick (object? sender, PopupMenu.MenuItemClickEventArgs e)
        {
            int index = (e.Item?.ItemId ?? 0) - 1;
            if ((index >= 0) && (index < m_shownItems.Count))
            {
                m_shownItems[index].Invoke();
            }
        }

        private void OnMenuDismissed (object? sender, PopupMenu.DismissEventArgs e)
        {
            if (sender is PopupMenu menu)
            {
                menu.MenuItemClick -= this.OnMenuItemClick;
                menu.DismissEvent -= this.OnMenuDismissed;
            }

            m_shownMenu = null;
            m_shownItems.Clear();
            this.SyncChecked(false);
            this.FlyoutClosed?.Invoke(this, EventArgs.Empty);
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>The fill, text and border one state draws</summary>
        private readonly record struct FaceColors (ThemedColor Fill, ThemedColor Text, ThemedColor Border);

        /// <summary>
        /// An icon in the menu, at the size a menu icon takes: a Drawable drawn into it, or path markup fitted into it and
        /// filled in one color.
        /// </summary>
        /// <remarks>
        /// The menu's icon view sizes itself to its icon's own size (wrap_content), so a glyph with no size of its own would
        /// show nothing, and a large image would show large; this reports the menu icon size whatever it holds. A Drawable
        /// can only have one set of bounds, and the one an app gives may be showing somewhere else too (a hidden toolbar
        /// item's icon is the same Drawable), so the menu draws its own copy where the Drawable can make one, and otherwise
        /// draws the shared one into its bounds and puts the old bounds back after.
        /// </remarks>
        private sealed class MenuIconDrawable : Drawable
        {
            private const int kOpaque = 255;

            private readonly int m_size;
            private readonly Drawable? m_image;
            private readonly bool m_isImageShared;
            private readonly PathMarkupData? m_pathData;
            private readonly Android.Graphics.Paint m_paint = new Android.Graphics.Paint(PaintFlags.AntiAlias);
            private AndroidPath? m_fittedPath;
            private int m_alpha = kOpaque;

            private MenuIconDrawable (int size, Drawable? image, bool isImageShared, PathMarkupData? pathData)
            {
                m_size = size;
                m_image = image;
                m_isImageShared = isImageShared;
                m_pathData = pathData;
                m_paint.SetStyle(Android.Graphics.Paint.Style.Fill);
            }

            public static MenuIconDrawable ForImage (Drawable image, int size, Resources? resources)
            {
                Drawable? copy = image.GetConstantState()?.NewDrawable(resources)?.Mutate();
                return new MenuIconDrawable(size, copy ?? image, isImageShared: copy == null, null);
            }

            public static MenuIconDrawable ForPath (PathMarkupData data, Color color, int size)
            {
                var icon = new MenuIconDrawable(size, null, false, data);
                icon.m_paint.Color = color;
                return icon;
            }

            public override int IntrinsicWidth => m_size;
            public override int IntrinsicHeight => m_size;
            public override int Opacity => (int)Format.Translucent;

            public override void Draw (Canvas canvas)
            {
                Rect bounds = this.Bounds;
                if (bounds.IsEmpty)
                {
                    return;
                }

                if (m_fittedPath != null)
                {
                    canvas.Save();
                    canvas.Translate(bounds.Left, bounds.Top);
                    canvas.DrawPath(m_fittedPath, m_paint);
                    canvas.Restore();
                }
                else if (m_image != null)
                {
                    // The image takes its alpha from a layer, so a shared one is left as the menu found it
                    const int kNoLayer = -1;
                    int layer = kNoLayer;
                    if (m_alpha < kOpaque)
                    {
                        layer = canvas.SaveLayerAlpha(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom, m_alpha);
                    }

                    if (m_isImageShared)
                    {
                        Rect ownBounds = m_image.CopyBounds();
                        m_image.SetBounds(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
                        m_image.Draw(canvas);
                        m_image.SetBounds(ownBounds.Left, ownBounds.Top, ownBounds.Right, ownBounds.Bottom);
                    }
                    else
                    {
                        m_image.Draw(canvas);
                    }

                    if (layer != kNoLayer)
                    {
                        canvas.RestoreToCount(layer);
                    }
                }
            }

            public override void SetAlpha (int alpha)
            {
                m_alpha = alpha;
                m_paint.Alpha = alpha;
                this.InvalidateSelf();
            }

            public override void SetColorFilter (ColorFilter? colorFilter)
            {
                m_paint.SetColorFilter(colorFilter);
                this.InvalidateSelf();
            }

            // A path is fitted once per size, and a copied image takes the bounds as its own, so drawing only draws
            protected override void OnBoundsChange (Rect bounds)
            {
                base.OnBoundsChange(bounds);
                if ((m_image != null) && !m_isImageShared)
                {
                    m_image.SetBounds(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
                }

                m_fittedPath?.Dispose();
                m_fittedPath = null;
                if ((m_pathData == null) || m_pathData.Bounds.IsEmpty || bounds.IsEmpty)
                {
                    return;
                }

                PathFit fit = PathFit.Compute(m_pathData.Bounds, bounds.Width(), bounds.Height(), ePathStretch.Uniform);
                m_fittedPath = m_pathData.ToAndroidPath(fit);
            }
        }

        // A down chevron filling its bounds: two strokes meeting at the bottom middle, rounded at their ends
        private sealed class ChevronDrawable : Drawable
        {
            private readonly Android.Graphics.Paint m_paint = new Android.Graphics.Paint(PaintFlags.AntiAlias);
            private readonly Android.Graphics.Path m_path = new Android.Graphics.Path();

            public ChevronDrawable (Color color, float thickness)
            {
                m_paint.Color = color;
                m_paint.StrokeWidth = thickness;
                m_paint.SetStyle(Android.Graphics.Paint.Style.Stroke);
                m_paint.StrokeCap = Android.Graphics.Paint.Cap.Round;
                m_paint.StrokeJoin = Android.Graphics.Paint.Join.Round;
            }

            public override int Opacity => (int)Format.Translucent;

            public override void Draw (Canvas canvas)
            {
                // Inset by half the stroke so the rounded ends stay inside the bounds
                Rect bounds = this.Bounds;
                float inset = m_paint.StrokeWidth / 2f;
                m_path.Reset();
                m_path.MoveTo(bounds.Left + inset, bounds.Top + inset);
                m_path.LineTo(bounds.ExactCenterX(), bounds.Bottom - inset);
                m_path.LineTo(bounds.Right - inset, bounds.Top + inset);
                canvas.DrawPath(m_path, m_paint);
            }

            public override void SetAlpha (int alpha)
            {
                m_paint.Alpha = alpha;
                this.InvalidateSelf();
            }

            public override void SetColorFilter (ColorFilter? colorFilter)
            {
                m_paint.SetColorFilter(colorFilter);
                this.InvalidateSelf();
            }
        }
    }
}
