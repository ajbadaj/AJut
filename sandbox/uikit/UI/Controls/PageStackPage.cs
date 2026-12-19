namespace AJutShowRoomUIKit.UI.Controls
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using AJut.UX;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using UIKit;

    /// <summary>
    /// The PageStack demos, the other showrooms' three: horizontal, vertical, and a few pages. The PageStack and
    /// progression button properties sit in a section at the top and turn all three at once: switches for the dots, the
    /// page count and the swipe, sliders for TransitionDuration, PagePeek and PageSpacing, and for the progression buttons'
    /// max length, edge margin, content margin, padding and corner radius, switches for IsGhost and custom Back and Next
    /// images, and an accent color. The pages are stocked from code because they are demo data, not layout, in
    /// translucent tints of their own like the other showrooms' pages.
    /// </summary>
    public sealed class PageStackPage : ShowroomPageController
    {
        private const float kHorizontalHeight = 180f;
        private const float kVerticalWidth = 260f;
        private const float kVerticalHeight = 240f;
        private const float kFewHeight = 120f;
        private const float kSliderWidth = 180f;

        // The accent the switch turns on, the WinUI3 page's
        private static readonly ColorArgb kStartingAccent = new ColorArgb(0xFF, 0x2E, 0x7D, 0x5B);

        private readonly UISwitch m_showDotsSwitch = new UISwitch { On = true };
        private readonly UISwitch m_showPageCountSwitch = new UISwitch { On = true };
        private readonly UISwitch m_swipeSwitch = new UISwitch { On = true };
        private readonly UISwitch m_customContentSwitch = new UISwitch { On = false };
        private readonly UISwitch m_ghostSwitch = new UISwitch { On = true };
        private readonly UISwitch m_accentSwitch = new UISwitch { On = false };
        private readonly ColorEditIngressControl m_accentEdit = new ColorEditIngressControl { EditColor = kStartingAccent };
        private readonly Knob m_transitionDuration = new Knob("TransitionDuration, in ms", 0f, 1500f, 600f);
        private readonly Knob m_pagePeek = new Knob("PagePeek", 0f, 60f, 16f);
        private readonly Knob m_pageSpacing = new Knob("PageSpacing", 0f, 30f, 8f);
        private readonly Knob m_buttonMaxLength = new Knob("MaxLength (0 runs the full length)", 0f, 250f, 90f);
        private readonly Knob m_buttonEdgeMargin = new Knob("EdgeMargin", 0f, 20f, 3f);
        private readonly Knob m_buttonContentMargin = new Knob("ContentMargin (end pages)", 0f, 40f, 3f);
        private readonly Knob m_buttonPaddingSides = new Knob("Padding, left and right", 0f, 20f, 9f);
        private readonly Knob m_buttonPaddingEnds = new Knob("Padding, top and bottom", 0f, 20f, 7f);
        private readonly Knob m_buttonCornerRadius = new Knob("CornerRadius", 0f, 30f, 0f);
        private readonly UIImage m_leftImage = UIImage.GetSystemImage("arrow.left.circle");
        private readonly UIImage m_rightImage = UIImage.GetSystemImage("arrow.right.circle");
        private readonly UIImage m_upImage = UIImage.GetSystemImage("arrow.up.circle");
        private readonly UIImage m_downImage = UIImage.GetSystemImage("arrow.down.circle");
        private readonly UILabel m_selectedIndexLabel = new UILabel();
        private readonly PageStack m_horizontal = new PageStack { DotReach = 3 };
        private readonly PageStack m_vertical = new PageStack { Orientation = UILayoutConstraintAxis.Vertical };
        private readonly PageStack m_few = new PageStack { SelectedIndex = 2 };

        // ===========[ Setup/Construction/Teardown ]===================================
        public PageStackPage () : base("PageStack")
        {
        }

        public override void ViewWillAppear (bool animated)
        {
            base.ViewWillAppear(animated);
            foreach (UISwitch toggle in this.Switches())
            {
                toggle.ValueChanged -= this.Knob_OnValueChanged;
                toggle.ValueChanged += this.Knob_OnValueChanged;
            }

            foreach (Knob knob in this.Knobs())
            {
                knob.Slider.ValueChanged -= this.Knob_OnValueChanged;
                knob.Slider.ValueChanged += this.Knob_OnValueChanged;
            }

            m_accentEdit.UserEditComplete -= this.AccentEdit_OnUserEditComplete;
            m_accentEdit.UserEditComplete += this.AccentEdit_OnUserEditComplete;
            m_horizontal.SelectedIndexChanged -= this.Horizontal_OnSelectedIndexChanged;
            m_horizontal.SelectedIndexChanged += this.Horizontal_OnSelectedIndexChanged;
        }

        public override void ViewDidDisappear (bool animated)
        {
            base.ViewDidDisappear(animated);
            foreach (UISwitch toggle in this.Switches())
            {
                toggle.ValueChanged -= this.Knob_OnValueChanged;
            }

            foreach (Knob knob in this.Knobs())
            {
                knob.Slider.ValueChanged -= this.Knob_OnValueChanged;
            }

            m_accentEdit.UserEditComplete -= this.AccentEdit_OnUserEditComplete;
            m_horizontal.SelectedIndexChanged -= this.Horizontal_OnSelectedIndexChanged;
        }

        // ===========[ Events ]===================================
        private void Knob_OnValueChanged (object sender, EventArgs e) => this.ApplyKnobs();

        private void AccentEdit_OnUserEditComplete (object sender, UserEditAppliedEventArgs e) => this.ApplyKnobs();

        private void Horizontal_OnSelectedIndexChanged (object sender, EventArgs e) => this.UpdateSelectedIndexLabel();

        // ===========[ Public Interface Methods ]===================================
        protected override void BuildPage ()
        {
            this.AddHeading("PageStack");
            this.AddText("BumpStack's sibling for paging: one page shows at a time, and the neighbor pages peek in, faded, past the page buttons. A tap on a page button or a dot runs an animated transition, and a swipe along the stack drags the pages with the finger, settling on the nearest page when let go, or on a flick, the next one. The dot strip shows DotReach dots each side of the current page, plus a smaller, faded edge dot while there are more pages past them; tapping an edge dot goes just past the range.");

            // 1. The knobs, for every stack below
            this.AddHeading("PageStack properties (every stack below)");
            this.AddDemoRow(new UILabel { Text = "ShowDots" }, m_showDotsSwitch);
            this.AddDemoRow(new UILabel { Text = "ShowPageCount" }, m_showPageCountSwitch);
            this.AddDemoRow(new UILabel { Text = "IsSwipeEnabled" }, m_swipeSwitch);
            this.AddKnob(m_transitionDuration);
            this.AddKnob(m_pagePeek);
            this.AddKnob(m_pageSpacing);

            this.AddText("Progression buttons, each knob a ProgressionButton property");
            this.AddKnob(m_buttonMaxLength);
            this.AddKnob(m_buttonEdgeMargin);
            this.AddKnob(m_buttonContentMargin);
            this.AddKnob(m_buttonPaddingSides);
            this.AddKnob(m_buttonPaddingEnds);
            this.AddKnob(m_buttonCornerRadius);
            this.AddDemoRow(new UILabel { Text = "Back and Forward ButtonContent images" }, m_customContentSwitch);
            this.AddDemoRow(new UILabel { Text = "IsGhost" }, m_ghostSwitch);
            this.AddDemoRow(new UILabel { Text = "PropagatedAccentColor" }, m_accentSwitch, m_accentEdit);

            // 2. Horizontal, 20 pages
            this.AddText("Horizontal, 20 pages, DotReach = 3");
            for (int index = 0; index < 20; ++index)
            {
                m_horizontal.Children.Add(_Page($"Page {index + 1}", index));
            }

            m_horizontal.HeightAnchor.ConstraintEqualTo(kHorizontalHeight).Active = true;
            this.AddWide(m_horizontal);
            this.UpdateSelectedIndexLabel();
            this.AddDemo(m_selectedIndexLabel);

            // 3. Vertical
            this.AddText("Vertical, 6 pages");
            for (int index = 0; index < 6; ++index)
            {
                m_vertical.Children.Add(_Page($"Card {index + 1}", index));
            }

            m_vertical.WidthAnchor.ConstraintEqualTo(kVerticalWidth).Active = true;
            m_vertical.HeightAnchor.ConstraintEqualTo(kVerticalHeight).Active = true;
            this.AddDemo(m_vertical);

            // 4. A few pages, starting on the last: the index is set before the pages are added
            this.AddText("Three pages, starting on the last");
            string[] words = { "First", "Second", "Third" };
            for (int index = 0; index < words.Length; ++index)
            {
                m_few.Children.Add(_Page(words[index], index));
            }

            m_few.HeightAnchor.ConstraintEqualTo(kFewHeight).Active = true;
            this.AddWide(m_few);
            this.ApplyKnobs();

            this.AddCode(@"
var stack = new PageStack { ShowDots = true, DotReach = 3, ShowPageCount = true };
stack.Children.Add(page); // each page is pinned to the page area
stack.SelectedIndex = 4;  // runs a transition to it
stack.IsSwipeEnabled = false; // the page buttons and dots only
stack.SelectedIndexChanged += this.OnPageChanged;

// The progression buttons are AJutButtons, run at most ProgressionButtonMaxLength (90 by default; 0 runs the full
// length) along their side, and sit ProgressionButtonEdgeMargin (3 by default) off the edge. The first and last
// pages sit ProgressionButtonContentMargin (3 by default) past their button.
stack.ProgressionButtonMaxLength = 120;
stack.ProgressionButtonCornerRadius = 4;
stack.ProgressionButtonPadding = new UIEdgeInsets(4, 8, 4, 8);
stack.ProgressionButtonIsGhost = false;
stack.ProgressionButtonPropagatedAccentColor = UIColor.SystemGreen;
stack.BackButtonContent = UIImage.GetSystemImage(""arrow.left.circle"");
stack.ForwardButtonContent = UIImage.GetSystemImage(""arrow.right.circle"");");
        }

        // ===========[ Helper Methods ]===================================
        // Turns every stack to the knobs as they stand, and shows each slider's value beside it
        private void ApplyKnobs ()
        {
            foreach (Knob knob in this.Knobs())
            {
                knob.Readout.Text = Math.Round(knob.Value).ToString(CultureInfo.CurrentCulture);
            }

            UIColor accent = m_accentSwitch.On ? m_accentEdit.EditColor.ToUIColor() : null;
            var padding = new UIEdgeInsets(
                (nfloat)m_buttonPaddingEnds.Value,
                (nfloat)m_buttonPaddingSides.Value,
                (nfloat)m_buttonPaddingEnds.Value,
                (nfloat)m_buttonPaddingSides.Value
            );

            foreach (PageStack stack in new[] { m_horizontal, m_vertical, m_few })
            {
                bool isHorizontal = stack.Orientation == UILayoutConstraintAxis.Horizontal;
                stack.ShowDots = m_showDotsSwitch.On;
                stack.ShowPageCount = m_showPageCountSwitch.On;
                stack.IsSwipeEnabled = m_swipeSwitch.On;
                stack.TransitionDuration = TimeSpan.FromMilliseconds(m_transitionDuration.Value);
                stack.PagePeek = m_pagePeek.Value;
                stack.PageSpacing = m_pageSpacing.Value;
                stack.ProgressionButtonMaxLength = m_buttonMaxLength.Value;
                stack.ProgressionButtonEdgeMargin = m_buttonEdgeMargin.Value;
                stack.ProgressionButtonContentMargin = m_buttonContentMargin.Value;
                stack.ProgressionButtonPadding = padding;
                stack.ProgressionButtonCornerRadius = m_buttonCornerRadius.Value;
                stack.ProgressionButtonIsGhost = m_ghostSwitch.On;
                stack.ProgressionButtonPropagatedAccentColor = accent;
                stack.BackButtonContent = m_customContentSwitch.On ? (isHorizontal ? m_leftImage : m_upImage) : null;
                stack.ForwardButtonContent = m_customContentSwitch.On ? (isHorizontal ? m_rightImage : m_downImage) : null;
            }
        }

        private void AddKnob (Knob knob)
        {
            knob.Slider.WidthAnchor.ConstraintEqualTo(kSliderWidth).Active = true;
            this.AddDemoRow(new UILabel { Text = knob.Name }, knob.Slider, knob.Readout);
        }

        private UISwitch[] Switches ()
        {
            return new[]
            {
                m_showDotsSwitch,
                m_showPageCountSwitch,
                m_swipeSwitch,
                m_customContentSwitch,
                m_ghostSwitch,
                m_accentSwitch,
            };
        }

        private Knob[] Knobs ()
        {
            return new[]
            {
                m_transitionDuration,
                m_pagePeek,
                m_pageSpacing,
                m_buttonMaxLength,
                m_buttonEdgeMargin,
                m_buttonContentMargin,
                m_buttonPaddingSides,
                m_buttonPaddingEnds,
                m_buttonCornerRadius,
            };
        }

        private void UpdateSelectedIndexLabel ()
        {
            m_selectedIndexLabel.Text = $"SelectedIndexChanged, SelectedIndex: {m_horizontal.SelectedIndex}";
        }

        // A page: a rounded tint with its name in the middle
        private static UIView _Page (string text, int index)
        {
            const int kTintAlpha = 0x88;
            const int kTintGreen = 0x90;
            const int kTintBlue = 0xC8;
            const float kCornerRadius = 6f;
            int tint = 70 + ((index * 37) % 150);

            var page = new UIView { BackgroundColor = UIColor.FromRGBA(tint, kTintGreen, kTintBlue, kTintAlpha), AccessibilityIdentifier = text };
            page.Layer.CornerRadius = kCornerRadius;

            var label = new UILabel { Text = text, TextColor = UIColor.Label, TranslatesAutoresizingMaskIntoConstraints = false };
            page.AddSubview(label);
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                label.CenterXAnchor.ConstraintEqualTo(page.CenterXAnchor),
                label.CenterYAnchor.ConstraintEqualTo(page.CenterYAnchor),
            });

            return page;
        }

        // ===========[ Subclasses/structs ]===================================
        /// <summary>One slider knob, named for the property it turns, and the readout showing its value</summary>
        private sealed class Knob
        {
            public Knob (string name, float min, float max, float startingValue)
            {
                this.Name = name;
                this.Slider = new UISlider { MinValue = min, MaxValue = max, Value = startingValue, Continuous = true };
                this.Readout = new UILabel { TextColor = UIColor.SecondaryLabel };
            }

            public string Name { get; }
            public UISlider Slider { get; }
            public UILabel Readout { get; }
            public double Value => this.Slider.Value;
        }
    }
}
