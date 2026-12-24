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
    using Android.Text;
    using Android.Text.Style;
    using Android.Util;
    using Android.Views;
    using Android.Widget;
    using AndroidPath = Android.Graphics.Path;

    /// <summary>
    /// A button that opens a menu of <see cref="MenuItems"/> when tapped, as WinUI3's PopupMenuButton does. It is an
    /// <see cref="AJutToggleButton"/>, checked while its menu is open: a tap opens the menu (or closes it), and Checked
    /// follows it. The menu is the SDK's PopupMenu, built from the items each time it opens: a separator divides groups, an
    /// item with Items of its own opens a submenu, a checkable item shows its check, and an item's Icon leads its text: a
    /// Drawable as it is, or path markup filled in the menu's text color, either dimmed with a disabled item. Every slot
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
            this.CloseMenu();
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
                    this.CloseMenu();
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
                    this.CloseMenu();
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
                this.CloseMenu();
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
            menu.MenuItemClick += this.OnMenuItemClick;
            menu.DismissEvent += this.OnMenuDismissed;
            m_shownMenu = menu;
            this.SyncChecked(true);
            menu.Show();
            this.FlyoutOpened?.Invoke(this, EventArgs.Empty);
        }

        // Closes the menu, and a submenu open from it.
        //
        // Where there is no room for a submenu beside its menu, as on a phone, the platform closes the menu's own popup as
        //  the submenu opens and shows the submenu in another, which PopupMenu keeps no hold of: its Dismiss then does
        //  nothing. Closing the submenu itself closes that popup, and the platform raises the menu's DismissEvent for it, so
        //  the button hears of the close as it would for the menu.
        private void CloseMenu ()
        {
            PopupMenu? menu = m_shownMenu;
            menu?.Dismiss();
            IMenu? entries = menu?.Menu;
            for (int index = 0; (m_shownMenu != null) && ReferenceEquals(m_shownMenu, menu) && (index < (entries?.Size() ?? 0)); ++index)
            {
                entries!.GetItem(index)?.SubMenu?.Close();
            }
        }

        // Each run of items between separators is a group, with the platform's divider between groups (Android 9 and up
        //  draws them). An item's id is its place in the shown list, plus one, since 0 is no id.
        private void AddItems (IMenu menu, IEnumerable<PopupMenuItem> items, bool isInSubmenu, ColorStateList? textColors)
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(28))
            {
                menu.SetGroupDividerEnabled(true);
            }

            // Labels line up when any entry at this level has an icon, so the ones without keep its room. Checks show only
            //  while something at this level is checked (ShowsChecks says why).
            List<PopupMenuItem> levelItems = new List<PopupMenuItem>(items);
            bool reservesIconRoom = levelItems.Exists(IsDrawableIcon);
            bool showsChecks = ShowsChecks(levelItems);
            foreach (IReadOnlyList<PopupMenuItem> group in PopupMenuItem.GroupBySeparators(levelItems))
            {
                int groupId = ++m_nextGroupId;
                foreach (PopupMenuItem item in group)
                {
                    m_shownItems.Add(item);
                    int id = m_shownItems.Count;
                    if (item.HasSubmenu && !isInSubmenu)
                    {
                        Java.Lang.ICharSequence title = this.BuildTitle(item, item.IsEnabled, reservesIconRoom, textColors);
                        ISubMenu submenu = menu.AddSubMenu(groupId, id, id, title)!;
                        submenu.Item!.SetEnabled(item.IsEnabled);
                        submenu.Item.SetContentDescription(item.Text);
                        this.AddItems(submenu, item.Items, isInSubmenu: true, textColors);
                    }
                    else if (item.HasSubmenu)
                    {
                        // Android menus go one submenu deep, so a submenu inside a submenu shows its title, then its items
                        //  as a group of their own
                        IMenuItem title = menu.Add(groupId, id, id, this.BuildTitle(item, isEnabled: false, reservesIconRoom, textColors))!;
                        title.SetEnabled(false);
                        title.SetContentDescription(item.Text);
                        this.AddItems(menu, item.Items, isInSubmenu: true, textColors);
                    }
                    else
                    {
                        bool showsCheck = showsChecks && item.IsCheckable;
                        IMenuItem entry = menu.Add(groupId, id, id, this.BuildTitle(item, item.CanInvoke, reservesIconRoom, textColors, showsCheck))!;
                        entry.SetEnabled(item.CanInvoke);
                        entry.SetContentDescription(item.Text);
                        if (showsCheck)
                        {
                            entry.SetCheckable(true);
                            entry.SetChecked(item.IsChecked);
                        }
                    }
                }
            }
        }

        // An entry's title: its text, led by its icon when it has one.
        //
        // The icon is drawn inside the title, as an image span, rather than in the menu's own icon slot (SetIcon with
        //  SetForceShowIcon). That slot is laid out by the device maker's menu item layout, and makers size it differently:
        //  on a Samsung One UI phone (API 37) the slot is narrower than the icon, so each icon drew over the first letters
        //  of its label, while the stock emulator laid the same menu out cleanly. A span is laid out by the title's own
        //  text, so the icon and its gap take the room they need on every device, and it works before Android 10, where
        //  SetForceShowIcon does not exist. Use the icon slot instead only where the platform's own menu look matters more
        //  than the same look everywhere.
        //
        // The span draws the Drawable as it is, outside the text's color, so a disabled entry's icon is dimmed here (path
        //  markup takes the disabled text color, an image the theme's disabled alpha). An entry with no icon at a level that
        //  has one gets a blank span of the same width, so every label starts in the same place. The placeholder the spans
        //  sit on is the object replacement character, which screen readers skip, and each entry's content description is
        //  its plain text as well.
        //
        // The platform draws a shown check at the entry's end, close against the text, so the title of an entry showing a
        //  check ends in a blank span that keeps its text a little further off it.
        private Java.Lang.ICharSequence BuildTitle (PopupMenuItem item, bool isEnabled, bool reservesIconRoom, ColorStateList? textColors, bool showsCheck = false)
        {
            const float kIconGap = 12f;
            const float kCheckGap = 16f;

            Drawable? icon = this.CreateMenuIcon(item, isEnabled, textColors);
            bool leadsWithIcon = (icon != null) || reservesIconRoom;
            if (!leadsWithIcon && !showsCheck)
            {
                return new Java.Lang.String(item.Text ?? string.Empty);
            }

            float density = this.Resources?.DisplayMetrics?.Density ?? 1f;
            var title = new SpannableStringBuilder();
            if (leadsWithIcon)
            {
                int iconSize = MenuIconSize(density);
                Drawable shown = icon ?? new ColorDrawable(Color.Transparent);
                shown.SetBounds(0, 0, iconSize, iconSize);
                AppendSpan(title, shown);
                AppendSpan(title, BlankOfWidth((int)Math.Round(kIconGap * density)));
            }

            title.Append(item.Text ?? string.Empty);
            if (showsCheck)
            {
                AppendSpan(title, BlankOfWidth((int)Math.Round(kCheckGap * density)));
            }

            return title;
        }

        // Adds a drawable to the end of a title, on a placeholder character of its own
        private static void AppendSpan (SpannableStringBuilder title, Drawable drawable)
        {
            const string kSpanPlaceholder = "\uFFFC";
            int start = title.Length();
            title.Append(kSpanPlaceholder);
            title.SetSpan(new CenteredIconSpan(drawable), start, start + 1, SpanTypes.ExclusiveExclusive);
        }

        private static Drawable BlankOfWidth (int width)
        {
            var blank = new ColorDrawable(Color.Transparent);
            blank.SetBounds(0, 0, width, 1);
            return blank;
        }

        private static int MenuIconSize (float density)
        {
            const float kMenuIconSize = 24f;
            return (int)Math.Round(kMenuIconSize * density);
        }

        private static bool IsDrawableIcon (PopupMenuItem item) => (item.Icon is Drawable) || (item.Icon is PathMarkupData);

        // A menu level shows checks only while one of its items is checked. The platform draws a checkable entry's check
        //  box whether it is checked or not, so a level of unchecked toggles would show only empty boxes: there, no entry
        //  is made checkable on the platform, the way a Mac menu leaves out its check column while nothing in it is on.
        //  Picking such an entry still flips its item, since the item itself stays checkable (OnMenuItemClick).
        private static bool ShowsChecks (List<PopupMenuItem> level) => level.Exists(item => item.IsCheckable && item.IsChecked);

        // An item's icon as its menu entry shows it: a Drawable, dimmed by the theme's disabled alpha when the item is
        //  disabled, or path markup filled in the menu's text color for the item's enabled state. Anything else is no icon,
        //  and is logged.
        private Drawable? CreateMenuIcon (PopupMenuItem item, bool isEnabled, ColorStateList? textColors)
        {
            if (item.Icon == null)
            {
                return null;
            }

            int size = MenuIconSize(this.Resources?.DisplayMetrics?.Density ?? 1f);
            switch (item.Icon)
            {
                case Drawable image:
                    MenuIconDrawable shownImage = MenuIconDrawable.ForImage(image, size, this.Resources);
                    if (!isEnabled)
                    {
                        shownImage.SetAlpha(this.ResolveDisabledAlpha());
                    }

                    return shownImage;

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

        // The alpha (0 to 255) the theme dims a disabled view by, or half where the theme has none
        private int ResolveDisabledAlpha ()
        {
            const float kFallbackDisabledAlpha = 0.5f;
            const int kOpaque = 255;

            float alpha = kFallbackDisabledAlpha;
            using var value = new TypedValue();
            if ((this.Context?.Theme != null) && this.Context.Theme.ResolveAttribute(Android.Resource.Attribute.DisabledAlpha, value, true))
            {
                alpha = value.Float;
            }

            return (int)Math.Round(Math.Clamp(alpha, 0f, 1f) * kOpaque);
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
        /// An image span centered on the text it sits in, with any height it has past the text's split evenly above and
        /// below it, so the text stays centered in its line beside the icon.
        /// </summary>
        /// <remarks>
        /// A stock ImageSpan, even with ALIGN_CENTER, reports its whole height above the baseline (DynamicDrawableSpan's
        /// getSize sets the line's ascent to the image's height and leaves its descent alone). An icon taller than the text
        /// then makes the line taller only above the text, and the menu centers that taller line in the row, so the icon and
        /// a check sat centered while the label sat low. This one widens the line's ascent and descent by the same amount
        /// around the text's own middle, and draws the image on that middle.
        /// </remarks>
        private sealed class CenteredIconSpan : ImageSpan
        {
            public CenteredIconSpan (Drawable drawable) : base(drawable)
            {
            }

            public override int GetSize (Android.Graphics.Paint paint, Java.Lang.ICharSequence? text, int start, int end, Android.Graphics.Paint.FontMetricsInt? fm)
            {
                Rect bounds = this.Drawable!.Bounds;
                if (fm != null)
                {
                    Android.Graphics.Paint.FontMetricsInt textMetrics = paint.GetFontMetricsInt()!;
                    int textMiddle = (textMetrics.Ascent + textMetrics.Descent) / 2;
                    int halfHeight = bounds.Height() / 2;
                    fm.Ascent = Math.Min(textMetrics.Ascent, textMiddle - halfHeight);
                    fm.Descent = Math.Max(textMetrics.Descent, textMiddle + halfHeight);
                    fm.Top = fm.Ascent;
                    fm.Bottom = fm.Descent;
                }

                return bounds.Right;
            }

            public override void Draw (Canvas canvas, Java.Lang.ICharSequence? text, int start, int end, float x, int top, int y, int bottom, Android.Graphics.Paint paint)
            {
                Drawable drawable = this.Drawable!;
                Android.Graphics.Paint.FontMetricsInt textMetrics = paint.GetFontMetricsInt()!;
                int textMiddle = y + ((textMetrics.Ascent + textMetrics.Descent) / 2);
                canvas.Save();
                canvas.Translate(x, textMiddle - (drawable.Bounds.Height() / 2));
                drawable.Draw(canvas);
                canvas.Restore();
            }
        }

        /// <summary>
        /// An icon in the menu, at the size a menu icon takes: a Drawable drawn into it, or path markup fitted into it and
        /// filled in one color.
        /// </summary>
        /// <remarks>
        /// A glyph has no size of its own, and an image may be any size, so this reports the menu icon size whatever it
        /// holds, and the entry's title gives it bounds of that size (BuildTitle). A Drawable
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
            public override int Alpha => m_alpha;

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
