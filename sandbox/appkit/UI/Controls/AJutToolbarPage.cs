namespace AJutShowRoomAppKit.UI.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AppKit;
    using CoreGraphics;

    // The AJutToolbar demo: a horizontal bar of buttons, toggles, a drop down and separators,
    // narrowed by a slider, a vertical bar sized by two, and a bar of every kind of icon, with a
    // line saying what was picked and what each bar has hidden.
    public sealed class AJutToolbarPage : ShowroomPage
    {
        private const double kFullShare = 100.0;
        private const double kVerticalHostWidth = 260.0;
        private const double kVerticalHostHeight = 320.0;
        private const double kSliderWidth = 320.0;

        // The sliders' sizes sit just under required, so a bar's own minimum size wins over them rather than conflicting
        private const float kBelowRequired = 999f;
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
        private readonly List<AJutToolbarRepeatButton> m_repeats = new List<AJutToolbarRepeatButton>();
        private readonly List<PopupMenuItem> m_insertItems = new List<PopupMenuItem>();
        private readonly AJutToolbar m_toolbar;
        private readonly AJutToolbar m_verticalToolbar;
        private readonly NSView m_toolbarHost;
        private readonly NSSlider m_width;
        private readonly AJutToolbar m_iconsToolbar;
        private readonly NSView m_iconsHost;
        private readonly NSSlider m_iconsWidth;
        private readonly AJutToolbarButton m_resetZoom;
        private readonly EnumToggleStrip m_labelOnlyShrink;
        private readonly EnumToggleStrip m_horizontalLabelOnlyShrink;
        private readonly NSSlider m_verticalWidth;
        private readonly NSSlider m_verticalHeight;
        private readonly NSTextField m_value;
        private NSLayoutConstraint m_widthConstraint;
        private NSLayoutConstraint m_iconsWidthConstraint;
        private NSLayoutConstraint m_verticalWidthConstraint;
        private NSLayoutConstraint m_verticalHeightConstraint;
        private int m_zoom = kStartingZoom;

        public AJutToolbarPage ()
            : base("AJutToolbar", "A bar of buttons, toggles and drop downs that gives way as it runs out of room. Narrow it with the slider: items lose their labels from the end of the bar, then hide, lowest priority first, into the overflow menu at its end. New, Save and Bold have a higher priority, so they stay longest. Labeled only has no icon, so once small it shrinks its label instead, as the switch under the slider says, and the switch sets the Icons bar's No icon the same way. The slider stops at the bar's SmallestSize, the least it can be.")
        {
            // 1. The horizontal bar, in a host it is narrowed inside
            m_toolbar = this.Track(new AJutToolbar());
            m_toolbar.Items.Add(this.Button(kNewIcon, "New", 2));
            m_toolbar.Items.Add(this.Button(kOpenIcon, "Open", 0));
            m_toolbar.Items.Add(this.Button(kSaveIcon, "Save", 2));
            m_toolbar.Items.Add(new AJutToolbarSeparator());
            m_toolbar.Items.Add(this.Button(kCutIcon, "Cut", 0));
            m_toolbar.Items.Add(this.Button(kCopyIcon, "Copy", 0));
            m_toolbar.Items.Add(this.Button(kPasteIcon, "Paste", 0));
            m_toolbar.Items.Add(new AJutToolbarSeparator());
            m_toolbar.Items.Add(this.Toggle(kBoldIcon, "Bold", 2));
            m_toolbar.Items.Add(this.Toggle(kItalicIcon, "Italic", 0));

            // The drop down's items are added in code, as PopupMenuItems
            var insert = new AJutToolbarDropDownButton { Icon = PathMarkup.Parse(kNewIcon), Label = "Insert" };
            foreach (string text in new[] { "Table", "Image", "Link" })
            {
                var item = new PopupMenuItem(text);
                item.Click += this.OnInsertItemClick;
                m_insertItems.Add(item);
                insert.MenuItems.Add(item);
            }

            m_toolbar.Items.Add(insert);
            m_toolbar.Items.Add(new AJutToolbarSeparator());
            m_toolbar.Items.Add(this.Button(null, "Labeled only", 0));

            m_toolbarHost = Host(m_toolbar);
            this.AddDemo(m_toolbarHost);

            m_width = Slider();
            m_width.Activated += this.OnWidthChanged;
            this.AddLabeledDemo("Width", m_width);
            m_horizontalLabelOnlyShrink = new EnumToggleStrip { SelectedItem = m_toolbar.LabelOnlyShrinkEffect };
            m_horizontalLabelOnlyShrink.SelectedItemChanged += this.OnLabelOnlyShrinkChanged;
            this.AddLabeledDemo("Label only shrink", m_horizontalLabelOnlyShrink);
            m_widthConstraint = ShareWidth(m_widthConstraint, m_toolbar, m_toolbarHost, m_width);

            m_value = ShowroomStyle.Understated("Nothing picked yet.");
            this.AddDemo(m_value);

            this.AddCode(
@"var toolbar = new AJutToolbar();
toolbar.Items.Add(new AJutToolbarButton { Icon = PathMarkup.Parse(newIcon), Label = ""New"", Priority = 2 });
toolbar.Items.Add(new AJutToolbarSeparator());
toolbar.Items.Add(new AJutToolbarToggleButton { Icon = boldImage, Label = ""Bold"" });
toolbar.Items.Add(new AJutToolbarRepeatButton { Icon = zoomInImage, Label = ""Zoom in"" });
toolbar.Items.Add(new AJutToolbarButton { Label = ""Reset zoom"", Initials = ""RZ"" });
toolbar.LabelOnlyShrinkEffect = eToolbarLabelOnlyShrinkEffect.Ellipsis;
toolbar.MinItemSize = 30;

var insert = new AJutToolbarDropDownButton { Icon = insertImage, Label = ""Insert"" };
insert.MenuItems.Add(new PopupMenuItem(""Table"", insertTableCommand));
toolbar.Items.Add(insert);

// What is hidden, for an app that lists it in its own menu
toolbar.ShowOverflowButton = false;
toolbar.HiddenItemsChanged += OnHiddenItemsChanged;"
            );

            // 2. The vertical bar, in a host of fixed size that the two sliders take a share of
            this.AddHeading("Vertical");
            this.AddText("A vertical bar: its width decides its labels, all together, and its height what hides. The first slider sets its width, the second its height. Zoom in and Zoom out are repeat buttons: hold one to keep zooming. Picked from the overflow menu, each zooms once. Reset zoom has no icon, so at full size it keeps an icon's space before its label, lining it up with the others. Small, it shrinks its label into the icon column as the switch above the bar says: its initials, its label trimmed with an ellipsis, or its label cut off. The sliders stop at the bar's SmallestSize, the least it can be.");
            m_verticalToolbar = this.Track(new AJutToolbar { Orientation = NSUserInterfaceLayoutOrientation.Vertical });
            m_verticalToolbar.Items.Add(this.Button(kSelectIcon, "Select", 1));
            m_verticalToolbar.Items.Add(this.Button(kDrawIcon, "Draw", 1));
            m_verticalToolbar.Items.Add(new AJutToolbarSeparator());
            m_verticalToolbar.Items.Add(this.Repeat(kNewIcon, "Zoom in", this.OnZoomInActivated));
            m_verticalToolbar.Items.Add(this.Repeat(kZoomOutIcon, "Zoom out", this.OnZoomOutActivated));
            m_resetZoom = new AJutToolbarButton { Label = "Reset zoom" };
            m_resetZoom.Activated += this.OnResetZoomActivated;
            m_verticalToolbar.Items.Add(m_resetZoom);

            var verticalHost = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
            m_verticalToolbar.TranslatesAutoresizingMaskIntoConstraints = false;
            verticalHost.AddSubview(m_verticalToolbar);
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                verticalHost.WidthAnchor.ConstraintEqualTo((nfloat)kVerticalHostWidth),
                verticalHost.HeightAnchor.ConstraintEqualTo((nfloat)kVerticalHostHeight),
                m_verticalToolbar.LeadingAnchor.ConstraintEqualTo(verticalHost.LeadingAnchor),
                m_verticalToolbar.TopAnchor.ConstraintEqualTo(verticalHost.TopAnchor),
            });

            m_verticalWidth = Slider();
            m_verticalWidth.Activated += this.OnVerticalSizeChanged;
            this.AddLabeledDemo("Width", m_verticalWidth);
            m_verticalHeight = Slider();
            m_verticalHeight.Activated += this.OnVerticalSizeChanged;
            this.AddLabeledDemo("Height", m_verticalHeight);
            // Every way a label-only item can shrink, for the vertical bar
            m_labelOnlyShrink = new EnumToggleStrip { SelectedItem = m_verticalToolbar.LabelOnlyShrinkEffect };
            m_labelOnlyShrink.SelectedItemChanged += this.OnLabelOnlyShrinkChanged;
            this.AddLabeledDemo("Label only shrink", m_labelOnlyShrink);
            this.AddDemo(verticalHost, eFillStackCrossAlignment.Start);

            // 3. Every kind of icon an item takes
            this.AddHeading("Icons");
            this.AddText("An icon is path markup, filled in the item's text color, or an NSImage: a template image (a system symbol, say) takes the text color too, and any other image draws as it is. An item with no icon keeps its label. Narrow the bar with its slider to push each kind into the overflow menu, and compare how it draws there.");
            var icons = this.Track(new AJutToolbar());
            m_iconsToolbar = icons;
            icons.Items.Add(this.Button(kSaveIcon, "Path markup", 0));
            icons.Items.Add(this.ImageButton(NSImage.GetSystemSymbol("star", "Star"), "Symbol"));
            icons.Items.Add(this.ImageButton(NSApplication.SharedApplication.ApplicationIconImage, "Full color"));
            icons.Items.Add(this.Button(null, "No icon", 0));
            var disabled = this.ImageButton(NSApplication.SharedApplication.ApplicationIconImage, "Disabled");
            disabled.Enabled = false;
            icons.Items.Add(disabled);
            m_iconsHost = Host(icons);
            this.AddDemo(m_iconsHost);

            m_iconsWidth = Slider();
            m_iconsWidth.Activated += this.OnWidthChanged;
            this.AddLabeledDemo("Width", m_iconsWidth);
            m_iconsWidthConstraint = ShareWidth(m_iconsWidthConstraint, icons, m_iconsHost, m_iconsWidth);

            this.AddCode(
@"new AJutToolbarButton { Icon = PathMarkup.Parse(""M2,2 L12,2 L14,4 L14,14 L2,14 Z""), Label = ""Path markup"" };
new AJutToolbarButton { Icon = NSImage.GetSystemSymbol(""star"", ""Star""), Label = ""Symbol"" };
new AJutToolbarButton { Icon = NSApplication.SharedApplication.ApplicationIconImage, Label = ""Full color"" };"
            );

            foreach (AJutToolbar toolbar in m_toolbars)
            {
                toolbar.HiddenItemsChanged += this.OnHiddenItemsChanged;
            }
        }

        protected override void OnTeardown ()
        {
            foreach (PopupMenuItem item in m_insertItems)
            {
                item.Click -= this.OnInsertItemClick;
            }

            foreach (AJutToolbarButton button in m_buttons)
            {
                button.Activated -= this.OnButtonActivated;
            }

            foreach (AJutToolbarToggleButton toggle in m_toggles)
            {
                toggle.IsCheckedChanged -= this.OnToggleCheckedChanged;
            }

            foreach (AJutToolbarRepeatButton repeat in m_repeats)
            {
                repeat.Activated -= this.OnZoomInActivated;
                repeat.Activated -= this.OnZoomOutActivated;
            }

            foreach (AJutToolbar toolbar in m_toolbars)
            {
                toolbar.HiddenItemsChanged -= this.OnHiddenItemsChanged;
            }

            m_width.Activated -= this.OnWidthChanged;
            m_iconsWidth.Activated -= this.OnWidthChanged;
            m_resetZoom.Activated -= this.OnResetZoomActivated;
            m_labelOnlyShrink.SelectedItemChanged -= this.OnLabelOnlyShrinkChanged;
            m_horizontalLabelOnlyShrink.SelectedItemChanged -= this.OnLabelOnlyShrinkChanged;
            m_verticalWidth.Activated -= this.OnVerticalSizeChanged;
            m_verticalHeight.Activated -= this.OnVerticalSizeChanged;
            m_insertItems.Clear();
            m_buttons.Clear();
            m_toggles.Clear();
            m_repeats.Clear();
            m_toolbars.Clear();
        }

        // ===========[ Events ]================================================
        private void OnButtonActivated (object sender, EventArgs e) => this.ShowValue($"Picked {((AJutToolbarButton)sender).Label}.");

        private void OnToggleCheckedChanged (object sender, EventArgs e)
        {
            var toggle = (AJutToolbarToggleButton)sender;
            this.ShowValue($"{toggle.Label} is {(toggle.IsChecked ? "on" : "off")}.");
        }

        // Each click of a held repeat button zooms one step
        private void OnZoomInActivated (object sender, EventArgs e) => this.Zoom(kZoomStep);
        private void OnZoomOutActivated (object sender, EventArgs e) => this.Zoom(-kZoomStep);
        private void OnResetZoomActivated (object sender, EventArgs e) => this.Zoom(kStartingZoom - m_zoom);

        // The vertical bar's switch sets it alone; the first bar's switch sets it and the Icons bar, the two horizontal bars.
        //  A bar's SmallestSize changes with it, and its sliders run from that, so each bar it sets is sized again.
        private void OnLabelOnlyShrinkChanged (object sender, EventArgs e)
        {
            if (sender == m_labelOnlyShrink)
            {
                m_verticalToolbar.LabelOnlyShrinkEffect = (eToolbarLabelOnlyShrinkEffect)m_labelOnlyShrink.SelectedItem;
                this.OnVerticalSizeChanged(m_verticalWidth, EventArgs.Empty);
                return;
            }

            var effect = (eToolbarLabelOnlyShrinkEffect)m_horizontalLabelOnlyShrink.SelectedItem;
            m_toolbar.LabelOnlyShrinkEffect = effect;
            m_iconsToolbar.LabelOnlyShrinkEffect = effect;
            this.OnWidthChanged(m_width, EventArgs.Empty);
            this.OnWidthChanged(m_iconsWidth, EventArgs.Empty);
        }

        private void OnInsertItemClick (object sender, EventArgs e) => this.ShowValue($"Inserted a {((PopupMenuItem)sender).Text}.");

        private void OnHiddenItemsChanged (object sender, EventArgs e)
        {
            var toolbar = (AJutToolbar)sender;
            string which = toolbar == m_verticalToolbar ? "The vertical bar" : (toolbar == m_toolbar ? "The bar" : "The icons bar");
            this.ShowValue(toolbar.HiddenItems.Count == 0 ? $"{which} hides nothing." : $"{which} hides {toolbar.HiddenItems.Count}.");
        }

        private void OnWidthChanged (object sender, EventArgs e)
        {
            if (sender == m_iconsWidth)
            {
                m_iconsWidthConstraint = ShareWidth(m_iconsWidthConstraint, m_iconsToolbar, m_iconsHost, m_iconsWidth);
            }
            else
            {
                m_widthConstraint = ShareWidth(m_widthConstraint, m_toolbar, m_toolbarHost, m_width);
            }
        }

        private void OnVerticalSizeChanged (object sender, EventArgs e)
        {
            CGSize smallest = m_verticalToolbar.SmallestSize;
            m_verticalWidthConstraint = Resize(m_verticalWidthConstraint, m_verticalToolbar.WidthAnchor, (double)smallest.Width, kVerticalHostWidth, m_verticalWidth.DoubleValue);
            m_verticalHeightConstraint = Resize(m_verticalHeightConstraint, m_verticalToolbar.HeightAnchor, (double)smallest.Height, kVerticalHostHeight, m_verticalHeight.DoubleValue);
        }

        // ===========[ Helper Methods ]========================================
        // A slider has no width of its own, and a labeled row does not stretch its demo, so it is given one
        private static NSSlider Slider ()
        {
            var slider = new NSSlider
            {
                MinValue = 0.0,
                MaxValue = kFullShare,
                DoubleValue = kFullShare,
                Continuous = true,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            slider.WidthAnchor.ConstraintEqualTo((nfloat)kSliderWidth).Active = true;
            return slider;
        }

        // Full is the bar's own size, and anything less runs from its SmallestSize up to the space it sits in, so the slider
        //  never asks for less than the bar can be
        private static NSLayoutConstraint Resize (NSLayoutConstraint current, NSLayoutDimension dimension, double smallest, double full, double share)
        {
            if (current != null)
            {
                current.Active = false;
            }

            if (share >= kFullShare)
            {
                return null;
            }

            double least = Math.Min(smallest, full);
            NSLayoutConstraint resized = dimension.ConstraintEqualTo((nfloat)(least + ((full - least) * share / kFullShare)));
            resized.Priority = kBelowRequired;
            resized.Active = true;
            return resized;
        }

        // A bar in a host as wide as the page and as tall as the bar, which a slider narrows the bar inside
        private static NSView Host (AJutToolbar toolbar)
        {
            var host = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
            toolbar.TranslatesAutoresizingMaskIntoConstraints = false;
            host.AddSubview(toolbar);
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                toolbar.LeadingAnchor.ConstraintEqualTo(host.LeadingAnchor),
                toolbar.TopAnchor.ConstraintEqualTo(host.TopAnchor),
                host.BottomAnchor.ConstraintEqualTo(toolbar.BottomAnchor),
            });

            return host;
        }

        // Full is the page's width, and anything less runs from the bar's SmallestSize up to it: the host's width times the
        //  share, plus the smallest times what is left of it
        private static NSLayoutConstraint ShareWidth (NSLayoutConstraint current, AJutToolbar toolbar, NSView host, NSSlider slider)
        {
            if (current != null)
            {
                current.Active = false;
            }

            double share = slider.DoubleValue / kFullShare;
            NSLayoutConstraint shared = toolbar.WidthAnchor.ConstraintEqualTo(host.WidthAnchor, (nfloat)share, (nfloat)((double)toolbar.SmallestSize.Width * (1.0 - share)));
            shared.Priority = kBelowRequired;
            shared.Active = true;
            return shared;
        }

        private AJutToolbar Track (AJutToolbar toolbar)
        {
            m_toolbars.Add(toolbar);
            return toolbar;
        }

        private AJutToolbarButton Button (string icon, string label, int priority)
        {
            var button = new AJutToolbarButton { Icon = (icon != null) ? PathMarkup.Parse(icon) : null, Label = label, Priority = priority };
            button.Activated += this.OnButtonActivated;
            m_buttons.Add(button);
            return button;
        }

        private AJutToolbarButton ImageButton (NSImage icon, string label)
        {
            var button = new AJutToolbarButton { Icon = icon, Label = label };
            button.Activated += this.OnButtonActivated;
            m_buttons.Add(button);
            return button;
        }

        private AJutToolbarRepeatButton Repeat (string icon, string label, EventHandler onActivated)
        {
            var repeat = new AJutToolbarRepeatButton { Icon = PathMarkup.Parse(icon), Label = label };
            repeat.Activated += onActivated;
            m_repeats.Add(repeat);
            return repeat;
        }

        private void Zoom (int step)
        {
            m_zoom = Math.Max(kZoomStep, m_zoom + step);
            this.ShowValue($"Zoom {m_zoom}%.");
        }

        private AJutToolbarToggleButton Toggle (string icon, string label, int priority)
        {
            var toggle = new AJutToolbarToggleButton { Icon = PathMarkup.Parse(icon), Label = label, Priority = priority };
            toggle.IsCheckedChanged += this.OnToggleCheckedChanged;
            m_toggles.Add(toggle);
            return toggle;
        }

        private void ShowValue (string text) => m_value.StringValue = text;
    }
}
