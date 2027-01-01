namespace AJut.UX.Controls
{
    using System;
    using AJut;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    /// <summary>What an <see cref="AJutToolbar"/> looks for in each of its Items, whatever AJut button the item is built on</summary>
    internal interface IAJutToolbarItem
    {
        /// <summary>What the bar works the item through, or null for a separator, which has no icon, label, or priority</summary>
        AJutToolbarItemCore Core { get; }
    }

    /// <summary>
    /// The part of an AJutToolbar item every button kind shares: its icon, label and priority, which look it shows (icon and
    /// label, icon only, or label only), its size in each look, how it draws its content, and the label standing in as its tooltip.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An item measures its small width as its minimum and its width with its label as its natural one, whichever it shows, so the
    /// bar learns both from one measure and an item goes small with only a redraw. An item with a label and no icon has no icon to
    /// fall back on when small, so its label shrinks instead, as the bar's LabelOnlyShrinkEffect says, into the icon column. No text
    /// ever crosses the item's padding, and no size is under the bar's MinItemSize. Sizes are desktop sizes: a 16 pixel icon, as
    /// WinUI3's and WPF's toolbars draw, rather than MobileLook's 20 for a touch screen.
    /// </para>
    /// <para>
    /// The bar is never held: it is the item's parent, for as long as the item is on it or in its overflow menu.
    /// </para>
    /// </remarks>
    internal sealed class AJutToolbarItemCore
    {
        /// <summary>The icon's square, in pixels</summary>
        internal const double kIconSize = 16.0;

        private readonly AJutButton m_owner;
        private readonly bool m_hasChevron;
        private object m_icon;
        private string m_label;
        private string m_initials;
        private int m_priority;
        private bool m_isSmall;
        private bool m_reservesIconSlot;
        private double m_minItemSize = MobileLook.AJutToolbar.DesktopMinItemSize;
        private eToolbarLabelOnlyShrinkEffect m_labelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Initials;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <param name="owner">The item, or the bar's overflow button</param>
        /// <param name="hasChevron">True for a drop down, which draws a chevron after its label</param>
        public AJutToolbarItemCore (AJutButton owner, bool hasChevron)
        {
            m_owner = owner;
            m_hasChevron = hasChevron;
            owner.IsGhost = true;
            owner.IsSymbolColored = true;
            owner.OnNotify += this.Owner_OnNotify;

            // Asked last, once the app's own handlers and the tooltip text it set have had their say, so the label only ever stands in
            //  for a tooltip that isn't there. The text itself is never written, since that would undo whatever the app keeps in it.
            Gtk.Widget.QueryTooltipSignal.Connect(owner, this.Owner_OnQueryTooltip, after: true, detail: null);
            owner.SetHasTooltip(true);
        }

        // ===========[ Events ]===================================
        private void Owner_OnNotify (GObject.Object sender, GObject.Object.NotifySignalArgs e)
        {
            switch (e.Pspec.GetName())
            {
                case "visible":
                    this.TellBar();
                    break;

                // GTK stops asking about a tooltip when an app sets its text to nothing
                case "has-tooltip" when !m_owner.GetHasTooltip():
                    m_owner.SetHasTooltip(true);
                    break;
            }
        }

        private bool Owner_OnQueryTooltip (Gtk.Widget sender, Gtk.Widget.QueryTooltipSignalArgs e)
        {
            if (!m_isSmall || !this.HasLabel)
            {
                return false;
            }

            e.Tooltip.SetText(m_label);
            return true;
        }

        // ===========[ Properties ]===================================
        /// <summary>The icon as it was given: a PathMarkupData, a Gdk.Paintable, a Gio.Icon, or null</summary>
        public object Icon
        {
            get => m_icon;
            set
            {
                m_icon = value;
                if (value is not (null or PathMarkupData or Gdk.Paintable or Gio.Icon))
                {
                    Logger.LogError($"{m_owner.GetType().Name} cannot show a {value.GetType().Name} as its icon: an icon is a PathMarkupData, a Gdk.Paintable, or a Gio.Icon");
                }

                this.OnContentChanged();
            }
        }

        /// <summary>The label, which is also what a screen reader calls the item</summary>
        public string Label
        {
            get => m_label;
            set
            {
                m_label = value;
                m_owner.SetAccessibleName(value);
                this.OnContentChanged();
            }
        }

        /// <summary>The initials a label-only item shows once small, under Initials. Null works them out from the label.</summary>
        public string Initials
        {
            get => m_initials;
            set
            {
                m_initials = value;
                m_owner.QueueResize();
            }
        }

        /// <summary>Higher stays on the bar longer</summary>
        public int Priority
        {
            get => m_priority;
            set
            {
                m_priority = value;
                m_owner.QueueResize();
            }
        }

        /// <summary>Whether the bar has made the item small. Set by the bar as it is given its room, so it may only redraw.</summary>
        public bool IsSmall
        {
            get => m_isSmall;
            set
            {
                if (m_isSmall != value)
                {
                    m_isSmall = value;
                    m_owner.QueueDraw();
                }
            }
        }

        /// <summary>
        /// Whether an item with no icon keeps an icon-sized slot before its label, so its label lines up with the labels of items that
        /// have one. Set by a vertical bar where any item has an icon. A horizontal bar never sets it.
        /// </summary>
        public bool ReservesIconSlot
        {
            get => m_reservesIconSlot;
            set
            {
                if (m_reservesIconSlot != value)
                {
                    m_reservesIconSlot = value;
                    m_owner.QueueResize();
                }
            }
        }

        /// <summary>The least the item is across and along the bar, as set on the bar</summary>
        public double MinItemSize
        {
            get => m_minItemSize;
            set
            {
                if (m_minItemSize != value)
                {
                    m_minItemSize = value;
                    m_owner.QueueResize();
                }
            }
        }

        /// <summary>How a label-only item's label shrinks once small, as set on the bar</summary>
        public eToolbarLabelOnlyShrinkEffect LabelOnlyShrinkEffect
        {
            get => m_labelOnlyShrinkEffect;
            set
            {
                if (m_labelOnlyShrinkEffect != value)
                {
                    m_labelOnlyShrinkEffect = value;
                    m_owner.QueueResize();
                }
            }
        }

        /// <summary>Whether the item shows an icon: a picture, or path markup with something in it</summary>
        public bool HasIcon => m_icon switch
        {
            PathMarkupData path => !path.Bounds.IsEmpty,
            Gdk.Paintable or Gio.Icon => true,
            _ => false,
        };

        private bool HasLabel => !String.IsNullOrEmpty(m_label);

        // A label with no icon: when small it shrinks its label rather than losing it
        private bool IsLabelOnly => !this.HasIcon && this.HasLabel;

        private bool IsCollapsed => m_isSmall && this.IsLabelOnly;

        private bool ShrinksToInitials => m_labelOnlyShrinkEffect == eToolbarLabelOnlyShrinkEffect.Initials;

        private string InitialsShown => m_initials ?? AJutToolbarRules.InitialsOf(m_label);

        // The least of its text a shrunk label-only item keeps, which sets its small width: its initials, its first letter and an
        //  ellipsis (an ellipsis alone would read as the overflow button), or under Clip nothing past its padding
        private string ShrunkTextFloor => m_labelOnlyShrinkEffect switch
        {
            eToolbarLabelOnlyShrinkEffect.Initials => this.InitialsShown,
            eToolbarLabelOnlyShrinkEffect.Ellipsis => AJutToolbarRules.ShortestEllipsisOf(m_label),
            _ => null,
        };

        private double InsetAlongText => m_owner.BorderThickness + MobileLook.AJutToolbar.ItemPaddingHorizontal;

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Across, the item's small width as its minimum and its width with its label as its natural one. Down, its height, which is
        /// the same in either look, so the bar never changes height as its labels go.
        /// </summary>
        public void Measure (Gtk.Orientation orientation, out int minimum, out int natural)
        {
            bool hasIconSlot = this.HasIcon || m_reservesIconSlot;
            if (orientation == Gtk.Orientation.Horizontal)
            {
                double small = this.IsLabelOnly
                    ? this.MeasureContent(false, this.ShrunkTextFloor)
                    : this.MeasureContent(hasIconSlot, null);
                minimum = this.AtLeastMinItemSize(small + (2.0 * this.InsetAlongText));
                natural = this.AtLeastMinItemSize(this.MeasureContent(hasIconSlot, m_label) + (2.0 * this.InsetAlongText));
                return;
            }

            double height = hasIconSlot ? kIconSize : 0.0;
            if (this.HasLabel || !this.HasIcon)
            {
                using (Pango.Layout line = m_owner.MakeText(m_label ?? String.Empty))
                {
                    line.GetPixelSize(out _, out int lineHeight);
                    height = Math.Max(height, lineHeight);
                }
            }

            minimum = this.AtLeastMinItemSize(height + (2.0 * (m_owner.BorderThickness + MobileLook.AJutToolbar.ItemPaddingVertical)));
            natural = minimum;
        }

        /// <summary>
        /// Draws the item's content in the state's foreground, from its leading edge: the icon, the label unless small (a label-only
        /// item's shrunk label once small), and a drop down's chevron. Text stops at the item's padding: a label that does not fit is
        /// cut off there, with an ellipsis under Ellipsis.
        /// </summary>
        public void DrawContent (Gtk.Snapshot snapshot, int width, int height, ColorArgb foreground)
        {
            const double kGap = MobileLook.AJutToolbar.IconLabelGap;

            bool isRightToLeft = m_owner.GetDirection() == Gtk.TextDirection.Rtl;
            double end = width - this.InsetAlongText - (m_hasChevron ? PopupMenuButton.kChevronWidth + kGap : 0.0);

            // Where the next part starts, from the item's leading edge
            double start = this.InsetAlongText;
            double gap = 0.0;

            // 1. The icon in its square, or an empty one, so the label starts where the other items' labels do. A label-only item made
            //  small has shrunk its label into the icon column, so it keeps none.
            if (this.HasIcon || (m_reservesIconSlot && !this.IsCollapsed))
            {
                if (this.HasIcon)
                {
                    this.DrawIcon(snapshot, _Mirror(start, kIconSize), (height - kIconSize) / 2.0, foreground);
                }

                start += kIconSize;
                gap = kGap;
            }

            // 2. The label
            if (this.HasLabel && (!m_isSmall || this.IsCollapsed))
            {
                start += gap;
                double room = Math.Max(0.0, end - start);
                double textWidth = this.DrawText(snapshot, _Mirror(start, room), room, height, isRightToLeft, foreground);
                start += textWidth;
                gap = kGap;
            }

            // 3. A drop down's chevron
            if (m_hasChevron)
            {
                start += gap;
                PopupMenuButton.AppendChevron(snapshot, _Mirror(start, PopupMenuButton.kChevronWidth), height, foreground);
            }

            double _Mirror (double x, double partWidth) => isRightToLeft ? width - x - partWidth : x;
        }

        // ===========[ Helper Methods ]===================================
        private int AtLeastMinItemSize (double size) => (int)Math.Ceiling(Math.Max(size, m_minItemSize));

        // The icon (or its empty slot), the text and the chevron, with a gap between each two that show
        private double MeasureContent (bool hasIconSlot, string text)
        {
            double width = 0.0;
            int parts = 0;
            if (hasIconSlot)
            {
                width += kIconSize;
                ++parts;
            }

            if (!String.IsNullOrEmpty(text))
            {
                using (Pango.Layout layout = m_owner.MakeText(text))
                {
                    layout.GetPixelSize(out int textWidth, out _);
                    width += textWidth;
                    ++parts;
                }
            }

            if (m_hasChevron)
            {
                width += PopupMenuButton.kChevronWidth;
                ++parts;
            }

            return width + (Math.Max(0, parts - 1) * MobileLook.AJutToolbar.IconLabelGap);
        }

        // Path markup fills in the foreground, and so does a symbolic icon, as GTK's own buttons draw one. Any other picture draws as it
        //  is, dimmed while the item is disabled.
        private void DrawIcon (Gtk.Snapshot snapshot, double x, double y, ColorArgb foreground)
        {
            const double kDisabledOpacity = 0.5;

            if (m_icon is PathMarkupData path)
            {
                snapshot.AppendFittedShape(path, x, y, kIconSize, kIconSize, foreground);
                return;
            }

            // Looked up each time, so it follows the desktop's icon theme and the window's scale. GTK keeps the ones it has loaded.
            Gdk.Paintable picture = (m_icon as Gdk.Paintable) ?? Gtk.IconTheme.GetForDisplay(m_owner.GetDisplay()).LookupByGicon(
                (Gio.Icon)m_icon,
                (int)kIconSize,
                m_owner.GetScaleFactor(),
                m_owner.GetDirection(),
                0
            );
            if ((picture is Gtk.IconPaintable named) && named.GetIsSymbolic())
            {
                snapshot.AppendTinted(picture, x, y, kIconSize, foreground);
                return;
            }

            snapshot.AppendPicture(picture, x, y, kIconSize, m_owner.IsSensitive() ? 1.0 : kDisabledOpacity);
        }

        /// <summary>Draws the text the item shows now from the start of its room, and answers how much of the room it took</summary>
        private double DrawText (Gtk.Snapshot snapshot, double left, double room, int height, bool isRightToLeft, ColorArgb foreground)
        {
            using (Pango.Layout text = m_owner.MakeText((this.IsCollapsed && this.ShrinksToInitials) ? this.InitialsShown : m_label))
            {
                if (this.IsCollapsed && (m_labelOnlyShrinkEffect == eToolbarLabelOnlyShrinkEffect.Ellipsis))
                {
                    text.SetEllipsize(Pango.EllipsizeMode.End);
                    text.SetWidth((int)(room * Pango.Constants.SCALE));
                }

                text.GetPixelSize(out int textWidth, out int textHeight);
                double textLeft = isRightToLeft ? left + room - textWidth : left;
                using (Graphene.Rect box = SnapshotXT.MakeRect(left, 0.0, room, height))
                {
                    snapshot.PushClip(box);
                    snapshot.AppendText(text, textLeft, (height - textHeight) / 2.0, foreground);
                    snapshot.Pop();
                }

                return Math.Min(textWidth, room);
            }
        }

        private void OnContentChanged ()
        {
            m_owner.QueueResize();
            this.TellBar();
        }

        // What an item shows can change how the others line up, and whether it shows at all what the overflow menu may list
        private void TellBar () => (m_owner.GetParent() as AJutToolbar)?.OnItemChanged();
    }
}
