namespace AJutShowRoomAppKit.UI.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using AppKit;
    using CoreGraphics;

    // The PageStack demos, the WinUI3 page's three: horizontal, vertical, and a few pages. The PageStack and progression
    // button properties sit in a section at the top and turn all three at once: ShowDots and ShowPageCount, sliders for
    // TransitionDuration, PagePeek and PageSpacing, and for the progression buttons' max length, edge margin, content
    // margin, padding and corner radius, checkboxes for IsGhost and custom Back and Next images, and an accent color. The
    // pages are stocked from code because they are demo data, not layout, in translucent tints of their own like the
    // WinUI3 page's.
    public sealed class PageStackPage : ShowroomPage
    {
        private const double kSliderWidth = 260.0;
        private const double kKnobSpacing = 8.0;

        // The accent the checkbox turns on, the WinUI3 page's
        private static readonly ColorArgb kStartingAccent = new ColorArgb(0xFF, 0x2E, 0x7D, 0x5B);

        private readonly ThemedCheckBox m_showDotsCheck;
        private readonly ThemedCheckBox m_showPageCountCheck;
        private readonly ThemedCheckBox m_customContentCheck;
        private readonly ThemedCheckBox m_ghostCheck;
        private readonly ThemedCheckBox m_accentCheck;
        private readonly ColorEditIngressControl m_accentEdit;
        private readonly Knob m_transitionDuration;
        private readonly Knob m_pagePeek;
        private readonly Knob m_pageSpacing;
        private readonly Knob m_buttonMaxLength;
        private readonly Knob m_buttonEdgeMargin;
        private readonly Knob m_buttonContentMargin;
        private readonly Knob m_buttonPaddingSides;
        private readonly Knob m_buttonPaddingEnds;
        private readonly Knob m_buttonCornerRadius;
        private readonly List<Knob> m_knobs = new List<Knob>();
        private readonly List<ThemedCheckBox> m_checks = new List<ThemedCheckBox>();
        private readonly NSImage m_leftImage = NSImage.GetSystemSymbol("arrow.left.circle", "Back");
        private readonly NSImage m_rightImage = NSImage.GetSystemSymbol("arrow.right.circle", "Next");
        private readonly NSImage m_upImage = NSImage.GetSystemSymbol("arrow.up.circle", "Back");
        private readonly NSImage m_downImage = NSImage.GetSystemSymbol("arrow.down.circle", "Next");
        private readonly PageStack m_horizontal;
        private readonly PageStack m_vertical;
        private readonly PageStack m_few;
        private readonly NSTextField m_selectedIndexLabel;

        public PageStackPage ()
            : base("PageStack", "BumpStack's sibling for paging: one page shows at a time, and the neighbor pages peek in, faded, past the page buttons. A click on a page button or a dot runs an animated transition. With the stack focused, the arrow keys, Home and End page too. The dot strip shows DotReach dots each side of the current page, plus a smaller, faded edge dot while there are more pages past them; clicking an edge dot goes just past the window.")
        {
            // 1. The knobs, for every stack below
            this.AddHeading("PageStack properties (every stack below)");
            m_showDotsCheck = this.AddCheck("ShowDots", isOn: true);
            m_showPageCountCheck = this.AddCheck("ShowPageCount", isOn: true);
            m_transitionDuration = this.AddKnob("TransitionDuration, in milliseconds", 0.0, 1500.0, 600.0);
            m_pagePeek = this.AddKnob("PagePeek", 0.0, 60.0, 16.0);
            m_pageSpacing = this.AddKnob("PageSpacing", 0.0, 30.0, 8.0);

            this.AddText("Progression buttons");
            m_buttonMaxLength = this.AddKnob("ProgressionButtonMaxLength (0 runs the full length)", 0.0, 250.0, 90.0);
            m_buttonEdgeMargin = this.AddKnob("ProgressionButtonEdgeMargin", 0.0, 20.0, 3.0);
            m_buttonContentMargin = this.AddKnob("ProgressionButtonContentMargin (end pages)", 0.0, 40.0, 3.0);
            m_buttonPaddingSides = this.AddKnob("ProgressionButtonPadding, left and right", 0.0, 20.0, 9.0);
            m_buttonPaddingEnds = this.AddKnob("ProgressionButtonPadding, top and bottom", 0.0, 20.0, 7.0);
            m_buttonCornerRadius = this.AddKnob("ProgressionButtonCornerRadius", 0.0, 30.0, 0.0);
            m_customContentCheck = this.AddCheck("BackButtonContent and ForwardButtonContent, as images", isOn: false);
            m_ghostCheck = this.AddCheck("ProgressionButtonIsGhost", isOn: true);
            m_accentCheck = this.AddCheck("ProgressionButtonPropagatedAccentColor", isOn: false);
            m_accentEdit = new ColorEditIngressControl { EditColor = kStartingAccent };
            m_accentEdit.EditColorChanged += this.OnKnobChanged;
            this.AddLabeledDemo("The accent", m_accentEdit);

            // 2. Horizontal, 20 pages
            m_horizontal = MakeStack(NSUserInterfaceLayoutOrientation.Horizontal, 420.0, 180.0);
            m_horizontal.DotReach = 3;
            for (int index = 0; index < 20; ++index)
            {
                m_horizontal.Children.Add(MakePage($"Page {index + 1}", index));
            }

            m_horizontal.SelectedIndexChanged += this.OnHorizontalSelectedIndexChanged;
            this.AddLabeledDemo("Horizontal, 20 pages, DotReach = 3", m_horizontal);
            m_selectedIndexLabel = ShowroomStyle.Body(String.Empty);
            this.UpdateSelectedIndexLabel();
            this.AddLabeledDemo("SelectedIndexChanged", m_selectedIndexLabel);

            // 3. Vertical
            m_vertical = MakeStack(NSUserInterfaceLayoutOrientation.Vertical, 260.0, 240.0);
            for (int index = 0; index < 6; ++index)
            {
                m_vertical.Children.Add(MakePage($"Card {index + 1}", index));
            }

            this.AddLabeledDemo("Vertical, 6 pages", m_vertical);

            // 4. A few pages, starting on the last: the index is set before the pages are added
            m_few = MakeStack(NSUserInterfaceLayoutOrientation.Horizontal, 420.0, 120.0);
            m_few.SelectedIndex = 2;
            string[] words = { "First", "Second", "Third" };
            for (int index = 0; index < words.Length; ++index)
            {
                m_few.Children.Add(MakePage(words[index], index));
            }

            this.AddLabeledDemo("Three pages, starting on the last", m_few);
            this.ApplyKnobs();

            this.AddCode(
@"var stack = new PageStack { ShowDots = true, DotReach = 3, ShowPageCount = true };
stack.Children.Add(page); // each page is pinned to the page area
stack.SelectedIndex = 4;  // runs a transition to it
stack.SelectedIndexChanged += this.OnPageChanged;

// The progression buttons are AJutButtons, run at most ProgressionButtonMaxLength (90 by default; 0 runs the full
// length) along their side, and sit ProgressionButtonEdgeMargin (3 by default) off the edge. The first and last
// pages sit ProgressionButtonContentMargin (3 by default) past their button.
stack.ProgressionButtonMaxLength = 120;
stack.ProgressionButtonCornerRadius = 4;
stack.ProgressionButtonPadding = new NSEdgeInsets(4, 8, 4, 8);
stack.ProgressionButtonIsGhost = false;
stack.ProgressionButtonPropagatedAccentColor = NSColor.SystemGreen;
stack.BackButtonContent = NSImage.GetSystemSymbol(""arrow.left.circle"", ""Back"");
stack.ForwardButtonContent = NSImage.GetSystemSymbol(""arrow.right.circle"", ""Next"");"
            );
        }

        protected override void OnTeardown ()
        {
            foreach (ThemedCheckBox check in m_checks)
            {
                check.Activated -= this.OnKnobChanged;
            }

            foreach (Knob knob in m_knobs)
            {
                knob.Slider.Activated -= this.OnKnobChanged;
            }

            m_accentEdit.EditColorChanged -= this.OnKnobChanged;
            m_horizontal.SelectedIndexChanged -= this.OnHorizontalSelectedIndexChanged;
        }

        private void OnHorizontalSelectedIndexChanged (object sender, EventArgs e) => this.UpdateSelectedIndexLabel();

        private void OnKnobChanged (object sender, EventArgs e) => this.ApplyKnobs();

        // Turns every stack to the knobs as they stand, and shows each slider's value beside it
        private void ApplyKnobs ()
        {
            foreach (Knob knob in m_knobs)
            {
                knob.Readout.StringValue = Math.Round(knob.Value).ToString(CultureInfo.CurrentCulture);
            }

            bool isCustomContent = m_customContentCheck.State == NSCellStateValue.On;
            NSColor accent = (m_accentCheck.State == NSCellStateValue.On) ? m_accentEdit.EditColor.ToNSColor() : null;
            var padding = new NSEdgeInsets(
                (nfloat)m_buttonPaddingEnds.Value,
                (nfloat)m_buttonPaddingSides.Value,
                (nfloat)m_buttonPaddingEnds.Value,
                (nfloat)m_buttonPaddingSides.Value
            );

            foreach (PageStack stack in new[] { m_horizontal, m_vertical, m_few })
            {
                bool isHorizontal = stack.Orientation == NSUserInterfaceLayoutOrientation.Horizontal;
                stack.ShowDots = m_showDotsCheck.State == NSCellStateValue.On;
                stack.ShowPageCount = m_showPageCountCheck.State == NSCellStateValue.On;
                stack.TransitionDuration = TimeSpan.FromMilliseconds(m_transitionDuration.Value);
                stack.PagePeek = m_pagePeek.Value;
                stack.PageSpacing = m_pageSpacing.Value;
                stack.ProgressionButtonMaxLength = m_buttonMaxLength.Value;
                stack.ProgressionButtonEdgeMargin = m_buttonEdgeMargin.Value;
                stack.ProgressionButtonContentMargin = m_buttonContentMargin.Value;
                stack.ProgressionButtonPadding = padding;
                stack.ProgressionButtonCornerRadius = m_buttonCornerRadius.Value;
                stack.ProgressionButtonIsGhost = m_ghostCheck.State == NSCellStateValue.On;
                stack.ProgressionButtonPropagatedAccentColor = accent;
                stack.BackButtonContent = isCustomContent ? (isHorizontal ? m_leftImage : m_upImage) : null;
                stack.ForwardButtonContent = isCustomContent ? (isHorizontal ? m_rightImage : m_downImage) : null;
            }
        }

        private void UpdateSelectedIndexLabel ()
        {
            m_selectedIndexLabel.StringValue = $"SelectedIndex: {m_horizontal.SelectedIndex}";
        }

        private ThemedCheckBox AddCheck (string title, bool isOn)
        {
            var check = new ThemedCheckBox { Title = title, State = isOn ? NSCellStateValue.On : NSCellStateValue.Off };
            check.Activated += this.OnKnobChanged;
            m_checks.Add(check);
            this.AddDemo(check, eFillStackCrossAlignment.Start);
            return check;
        }

        // A labeled slider with its value beside it
        private Knob AddKnob (string label, double min, double max, double startingValue)
        {
            var slider = new NSSlider
            {
                MinValue = min,
                MaxValue = max,
                DoubleValue = startingValue,
                Continuous = true,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            slider.WidthAnchor.ConstraintEqualTo((nfloat)kSliderWidth).Active = true;
            slider.Activated += this.OnKnobChanged;

            NSTextField readout = ShowroomStyle.Understated(String.Empty);
            var row = new FillStack(NSUserInterfaceLayoutOrientation.Horizontal, spacing: kKnobSpacing);
            row.Add(slider, alignment: eFillStackCrossAlignment.Center);
            row.Add(readout, alignment: eFillStackCrossAlignment.Center);
            this.AddLabeledDemo(label, row);

            var knob = new Knob(slider, readout);
            m_knobs.Add(knob);
            return knob;
        }

        private static PageStack MakeStack (NSUserInterfaceLayoutOrientation orientation, double width, double height)
        {
            var stack = new PageStack
            {
                Orientation = orientation,
                BorderColorKey = ThemedColorKeys.BumpStack_ButtonBorder,
                BorderThickness = 1.0,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };

            stack.WidthAnchor.ConstraintEqualTo((nfloat)width).Active = true;
            stack.HeightAnchor.ConstraintEqualTo((nfloat)height).Active = true;
            return stack;
        }

        // A page: a rounded tint with its name in the middle
        private static NSView MakePage (string text, int index)
        {
            const byte kTintAlpha = 0x88;
            const byte kTintGreen = 0x90;
            const byte kTintBlue = 0xC8;
            byte tint = (byte)(70 + ((index * 37) % 150));

            var page = new NSView { WantsLayer = true, Identifier = text };
            page.Layer.BackgroundColor = new CGColor((nfloat)(tint / 255.0), (nfloat)(kTintGreen / 255.0), (nfloat)(kTintBlue / 255.0), (nfloat)(kTintAlpha / 255.0));
            page.Layer.CornerRadius = 6;

            NSTextField label = ShowroomStyle.Body(text);
            label.TranslatesAutoresizingMaskIntoConstraints = false;
            page.AddSubview(label);
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                label.CenterXAnchor.ConstraintEqualTo(page.CenterXAnchor),
                label.CenterYAnchor.ConstraintEqualTo(page.CenterYAnchor),
            });

            return page;
        }

        // One slider knob and the readout showing its value
        private sealed class Knob
        {
            public Knob (NSSlider slider, NSTextField readout)
            {
                this.Slider = slider;
                this.Readout = readout;
            }

            public NSSlider Slider { get; }
            public NSTextField Readout { get; }
            public double Value => this.Slider.DoubleValue;
        }
    }
}
