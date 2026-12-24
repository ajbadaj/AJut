namespace AJutShowRoomGtk.UI.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;

    // The AJutToolbar demo: a horizontal bar of buttons, toggles, a drop down and separators, narrowed by a slider, a vertical bar
    // sized by two, and a bar of every kind of icon, with a line saying what was picked and what each bar has hidden.
    public sealed class AJutToolbarPage : ShowroomPage
    {
        private const int kBarRoom = 700;
        private const int kVerticalWidth = 260;
        private const int kVerticalHeight = 320;
        private const int kZoomStep = 10;
        private const int kStartingZoom = 100;

        private const string kNewIcon = "M7,2 L9,2 L9,7 L14,7 L14,9 L9,9 L9,14 L7,14 L7,9 L2,9 L2,7 L7,7 Z";
        private const string kOpenIcon = "M1,4 L6,4 L8,6 L15,6 L15,13 L1,13 Z";
        private const string kSaveIcon = "M2,2 L12,2 L14,4 L14,14 L2,14 Z M5,2 L5,6 L11,6 L11,2 Z";
        private const string kCutIcon = "M3,2 L8,7 L13,2 L14,3 L9,8 L14,13 L13,14 L8,9 L3,14 L2,13 L7,8 L2,3 Z";
        private const string kCopyIcon = "M5,1 L14,1 L14,11 L12,11 L12,3 L5,3 Z M2,5 L11,5 L11,15 L2,15 Z";
        private const string kPasteIcon = "M3,3 L13,3 L13,15 L3,15 Z M6,1 L10,1 L10,4 L6,4 Z";
        private const string kBoldIcon = "M4,2 L10,2 L12,4 L12,7 L10,8 L13,10 L13,13 L11,15 L4,15 Z";
        private const string kItalicIcon = "M7,2 L13,2 L13,4 L11,4 L8,12 L10,12 L10,14 L4,14 L4,12 L6,12 L9,4 L7,4 Z";
        private const string kSelectIcon = "M3,1 L13,10 L8,10 L10,15 L8,16 L6,11 L3,14 Z";
        private const string kDrawIcon = "M11,1 L15,5 L6,14 L2,15 L1,14 L2,10 Z";
        private const string kZoomOutIcon = "M2,7 L14,7 L14,9 L2,9 Z";

        private readonly List<AJutToolbar> m_toolbars = new List<AJutToolbar>();
        private readonly List<AJutToolbarButton> m_buttons = new List<AJutToolbarButton>();
        private readonly List<AJutToolbarToggleButton> m_toggles = new List<AJutToolbarToggleButton>();
        private readonly List<PopupMenuItem> m_insertItems = new List<PopupMenuItem>();
        private readonly AJutToolbar m_toolbar;
        private readonly AJutToolbar m_verticalToolbar;
        private readonly AJutToolbar m_iconsToolbar;
        private readonly AJutToolbarRepeatButton m_zoomIn = AJutToolbarRepeatButton.New();
        private readonly AJutToolbarRepeatButton m_zoomOut = AJutToolbarRepeatButton.New();
        private readonly AJutToolbarButton m_resetZoom = AJutToolbarButton.New();
        private readonly EnumToggleStrip m_labelOnlyShrink = EnumToggleStrip.New();
        private readonly EnumToggleStrip m_verticalLabelOnlyShrink = EnumToggleStrip.New();
        private readonly Gtk.Label m_value = ShowroomStyle.Understated("Nothing picked yet.");
        private int m_zoom = kStartingZoom;

        public AJutToolbarPage ()
            : base("AJutToolbar", "A bar of buttons, toggles and drop downs that gives way as it runs out of room. Narrow it by its divider: items lose their labels from the end of the bar, then hide, lowest priority first, into the overflow menu at its end. New, Save and Bold have a higher priority, so they stay longest. Labeled only has no icon, so once small it shrinks its label instead, as the switch says, and the switch sets the Icons bar's No icon the same way. The bar goes no smaller than its SmallestSize.")
        {
            // 1. The horizontal bar
            m_toolbar = this.Track(AJutToolbar.New());
            m_toolbar.Items.Add(this.Button(PathMarkup.Parse(kNewIcon), "New", 2));
            m_toolbar.Items.Add(this.Button(PathMarkup.Parse(kOpenIcon), "Open"));
            m_toolbar.Items.Add(this.Button(PathMarkup.Parse(kSaveIcon), "Save", 2));
            m_toolbar.Items.Add(AJutToolbarSeparator.New());
            m_toolbar.Items.Add(this.Button(PathMarkup.Parse(kCutIcon), "Cut"));
            m_toolbar.Items.Add(this.Button(PathMarkup.Parse(kCopyIcon), "Copy"));
            m_toolbar.Items.Add(this.Button(PathMarkup.Parse(kPasteIcon), "Paste"));
            m_toolbar.Items.Add(AJutToolbarSeparator.New());
            m_toolbar.Items.Add(this.Toggle(kBoldIcon, "Bold", 2));
            m_toolbar.Items.Add(this.Toggle(kItalicIcon, "Italic"));

            // The drop down's items are added in code, as PopupMenuItems
            AJutToolbarDropDownButton insert = AJutToolbarDropDownButton.New();
            insert.Icon = PathMarkup.Parse(kNewIcon);
            insert.Label = "Insert";
            foreach (string text in new[] { "Table", "Image", "Link" })
            {
                var item = new PopupMenuItem(text);
                item.Click += this.InsertItem_Click;
                m_insertItems.Add(item);
                insert.MenuItems.Add(item);
            }

            m_toolbar.Items.Add(insert);
            m_toolbar.Items.Add(AJutToolbarSeparator.New());
            m_toolbar.Items.Add(this.Button(null, "Labeled only"));
            this.AddDemo(MakeResizable(m_toolbar, Gtk.Orientation.Horizontal, kBarRoom), Gtk.Align.Fill);
            m_labelOnlyShrink.SelectedItem = m_toolbar.LabelOnlyShrinkEffect;
            m_labelOnlyShrink.SelectedItemChanged += this.LabelOnlyShrink_SelectedItemChanged;
            this.AddLabeledDemo("Label only shrink", m_labelOnlyShrink);
            this.AddDemo(m_value);

            this.AddCode(
@"AJutToolbar toolbar = AJutToolbar.New();
AJutToolbarButton create = AJutToolbarButton.New();
create.Icon = PathMarkup.Parse(newIcon);
create.Label = ""New"";
create.Priority = 2;
toolbar.Items.Add(create);
toolbar.Items.Add(AJutToolbarSeparator.New());

AJutToolbarDropDownButton insert = AJutToolbarDropDownButton.New();
insert.Icon = Gio.ThemedIcon.New(""insert-object-symbolic"");
insert.Label = ""Insert"";
insert.MenuItems.Add(new PopupMenuItem(""Table"", insertTableCommand));
toolbar.Items.Add(insert);

toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Ellipsis;
toolbar.MinItemSize = 30;

// What is hidden, for an app that lists it in its own menu
toolbar.ShowOverflowButton = false;
toolbar.HiddenItemsChanged += this.OnHiddenItemsChanged;"
            );

            // 2. The vertical bar
            this.AddHeading("Vertical");
            this.AddText("A vertical bar: its width decides its labels, all together, and its height what hides. One divider sets its width, the other its height. Zoom in and Zoom out are repeat buttons: hold one to keep zooming. Picked from the overflow menu, each zooms once. Reset zoom has no icon, so at full size it keeps an icon's space before its label, lining it up with the others. Small, it shrinks its label into the icon column as the switch says.");
            m_verticalToolbar = this.Track(AJutToolbar.New());
            m_verticalToolbar.Orientation = Gtk.Orientation.Vertical;
            m_verticalToolbar.Items.Add(this.Button(PathMarkup.Parse(kSelectIcon), "Select", 1));
            m_verticalToolbar.Items.Add(this.Button(PathMarkup.Parse(kDrawIcon), "Draw", 1));
            m_verticalToolbar.Items.Add(AJutToolbarSeparator.New());
            m_zoomIn.Icon = PathMarkup.Parse(kNewIcon);
            m_zoomIn.Label = "Zoom in";
            m_zoomIn.Clicked += this.ZoomIn_Clicked;
            m_verticalToolbar.Items.Add(m_zoomIn);
            m_zoomOut.Icon = PathMarkup.Parse(kZoomOutIcon);
            m_zoomOut.Label = "Zoom out";
            m_zoomOut.Clicked += this.ZoomOut_Clicked;
            m_verticalToolbar.Items.Add(m_zoomOut);
            m_resetZoom.Label = "Reset zoom";
            m_resetZoom.Clicked += this.ResetZoom_Clicked;
            m_verticalToolbar.Items.Add(m_resetZoom);

            Gtk.Widget tall = MakeResizable(m_verticalToolbar, Gtk.Orientation.Vertical, kVerticalHeight / 2);
            tall.SetSizeRequest(-1, kVerticalHeight);
            Gtk.Widget wide = MakeResizable(tall, Gtk.Orientation.Horizontal, kVerticalWidth / 2);
            wide.SetSizeRequest(kVerticalWidth, -1);
            m_verticalLabelOnlyShrink.SelectedItem = m_verticalToolbar.LabelOnlyShrinkEffect;
            m_verticalLabelOnlyShrink.SelectedItemChanged += this.LabelOnlyShrink_SelectedItemChanged;
            this.AddLabeledDemo("Label only shrink", m_verticalLabelOnlyShrink);
            this.AddDemo(wide);

            // 3. Every kind of icon an item takes
            this.AddHeading("Icons");
            this.AddText("An icon is path markup or a symbolic Gio.Icon, drawn in the item's text color, or any other Gio.Icon or Gdk.Paintable, drawn as it is. An item with no icon keeps its label. Narrow the bar to push each kind into the overflow menu, and compare how it draws there.");
            m_iconsToolbar = this.Track(AJutToolbar.New());
            m_iconsToolbar.Items.Add(this.Button(PathMarkup.Parse(kSaveIcon), "Path markup"));
            m_iconsToolbar.Items.Add(this.Button(Gio.ThemedIcon.New("starred-symbolic"), "Symbolic"));
            m_iconsToolbar.Items.Add(this.Button(Gio.ThemedIcon.New("folder"), "Full color"));
            m_iconsToolbar.Items.Add(this.Button(null, "No icon"));
            AJutToolbarButton disabled = this.Button(Gio.ThemedIcon.New("folder"), "Disabled");
            disabled.SetSensitive(false);
            m_iconsToolbar.Items.Add(disabled);
            this.AddDemo(MakeResizable(m_iconsToolbar, Gtk.Orientation.Horizontal, kBarRoom), Gtk.Align.Fill);
        }

        protected override void OnTeardown ()
        {
            foreach (PopupMenuItem item in m_insertItems)
            {
                item.Click -= this.InsertItem_Click;
            }

            foreach (AJutToolbarButton button in m_buttons)
            {
                button.Clicked -= this.Button_Clicked;
            }

            foreach (AJutToolbarToggleButton toggle in m_toggles)
            {
                toggle.IsCheckedChanged -= this.Toggle_IsCheckedChanged;
            }

            foreach (AJutToolbar toolbar in m_toolbars)
            {
                toolbar.HiddenItemsChanged -= this.Toolbar_HiddenItemsChanged;
            }

            m_zoomIn.Clicked -= this.ZoomIn_Clicked;
            m_zoomOut.Clicked -= this.ZoomOut_Clicked;
            m_resetZoom.Clicked -= this.ResetZoom_Clicked;
            m_labelOnlyShrink.SelectedItemChanged -= this.LabelOnlyShrink_SelectedItemChanged;
            m_verticalLabelOnlyShrink.SelectedItemChanged -= this.LabelOnlyShrink_SelectedItemChanged;
        }

        // ===========[ Events ]================================================
        private void Button_Clicked (object sender, EventArgs e) => m_value.SetText($"Picked {((AJutToolbarButton)sender).Label}.");
        private void InsertItem_Click (object sender, EventArgs e) => m_value.SetText($"Inserted a {((PopupMenuItem)sender).Text}.");

        private void Toggle_IsCheckedChanged (object sender, EventArgs e)
        {
            var toggle = (AJutToolbarToggleButton)sender;
            m_value.SetText($"{toggle.Label} is {(toggle.IsChecked ? "on" : "off")}.");
        }

        // Each click of a held repeat button zooms one step
        private void ZoomIn_Clicked (object sender, EventArgs e) => this.Zoom(kZoomStep);
        private void ZoomOut_Clicked (object sender, EventArgs e) => this.Zoom(-kZoomStep);
        private void ResetZoom_Clicked (object sender, EventArgs e) => this.Zoom(kStartingZoom - m_zoom);

        // The vertical bar's switch sets it alone, and the first bar's sets the two horizontal bars
        private void LabelOnlyShrink_SelectedItemChanged (object sender, EventArgs e)
        {
            var effect = (eToolbarLabelOnlyShrinkEffect)((EnumToggleStrip)sender).SelectedItem;
            if (sender == m_verticalLabelOnlyShrink)
            {
                m_verticalToolbar.LabelOnlyShrinkEffect = effect;
                return;
            }

            m_toolbar.LabelOnlyShrinkEffect = effect;
            m_iconsToolbar.LabelOnlyShrinkEffect = effect;
        }

        private void Toolbar_HiddenItemsChanged (object sender, EventArgs e)
        {
            var toolbar = (AJutToolbar)sender;
            string which = (toolbar == m_verticalToolbar) ? "The vertical bar" : ((toolbar == m_toolbar) ? "The bar" : "The icons bar");
            m_value.SetText((toolbar.HiddenItems.Count == 0) ? $"{which} hides nothing." : $"{which} hides {toolbar.HiddenItems.Count}.");
        }

        // ===========[ Helper Methods ]========================================
        /// <summary>A widget with a divider after it to size it by, down to the least it asks for</summary>
        private static Gtk.Widget MakeResizable (Gtk.Widget widget, Gtk.Orientation orientation, int length)
        {
            Gtk.Paned paned = Gtk.Paned.New(orientation);
            paned.SetStartChild(widget);
            paned.SetShrinkStartChild(false);
            paned.SetResizeStartChild(true);
            paned.SetEndChild(Gtk.Box.New(orientation, 0));
            paned.SetPosition(length);
            return paned;
        }

        private AJutToolbar Track (AJutToolbar toolbar)
        {
            toolbar.HiddenItemsChanged += this.Toolbar_HiddenItemsChanged;
            m_toolbars.Add(toolbar);
            return toolbar;
        }

        private AJutToolbarButton Button (object icon, string label, int priority = 0)
        {
            AJutToolbarButton button = AJutToolbarButton.New();
            button.Icon = icon;
            button.Label = label;
            button.Priority = priority;
            button.Clicked += this.Button_Clicked;
            m_buttons.Add(button);
            return button;
        }

        private AJutToolbarToggleButton Toggle (string icon, string label, int priority = 0)
        {
            AJutToolbarToggleButton toggle = AJutToolbarToggleButton.New();
            toggle.Icon = PathMarkup.Parse(icon);
            toggle.Label = label;
            toggle.Priority = priority;
            toggle.IsCheckedChanged += this.Toggle_IsCheckedChanged;
            m_toggles.Add(toggle);
            return toggle;
        }

        private void Zoom (int step)
        {
            m_zoom = Math.Max(kZoomStep, m_zoom + step);
            m_value.SetText($"Zoom {m_zoom}%.");
        }
    }
}
