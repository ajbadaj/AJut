namespace AJutShowRoomAndroid
{
    using System;
    using System.Collections.Generic;
    using AJut;
    using AJut.UX;
    using AJut.UX.CodeBinding;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using Android.Graphics;
    using Android.Graphics.Drawables;
    using Android.Views;
    using Android.Widget;

    /// <summary>
    /// The PageStack demos, the WinUI3 and AppKit pages' three: horizontal, vertical, and a few pages. A section at the top
    /// turns every stack at once: checkboxes for the dots, the page count and swiping, sliders for TransitionDuration,
    /// PagePeek and PageSpacing and for the progression buttons' max length, edge margin, content margin, padding and
    /// corner radius, and checkboxes for ghosting, custom Back and Next content, and an accent. The first two stacks are
    /// stocked from code because their pages are demo data, in translucent tints of their own like the WinUI3 page's; the
    /// third declares its pages in the layout, with the selected index set before they are added.
    /// </summary>
    public sealed class PageStackPage : ShowroomPage
    {
        private const int kHorizontalPageCount = 20;
        private const int kVerticalPageCount = 6;

        private readonly List<Knob> m_knobs = new List<Knob>();
        private readonly List<CheckBox> m_checks = new List<CheckBox>();
        private PageStack? m_horizontal;
        private PageStack? m_vertical;
        private PageStack? m_few;
        private CheckBox? m_showDotsCheck;
        private CheckBox? m_showPageCountCheck;
        private CheckBox? m_swipeCheck;
        private CheckBox? m_customContentCheck;
        private CheckBox? m_ghostCheck;
        private CheckBox? m_accentCheck;
        private ColorEditIngressControl? m_accentColor;
        private Knob? m_transition;
        private Knob? m_peek;
        private Knob? m_spacing;
        private Knob? m_maxLength;
        private Knob? m_edgeMargin;
        private Knob? m_contentMargin;
        private Knob? m_paddingSides;
        private Knob? m_paddingEnds;
        private Knob? m_cornerRadius;
        private TextView? m_selectedIndexLabel;
        private Color m_captionColor;
        private float m_density = 1f;

        public override string Title => "PageStack";

        public override int LayoutId => Resource.Layout.demo_page_stack;

        public override int MarkupSourceId => Resource.Raw.demo_page_stack_source;

        public override void Bind (View root, MainActivity host, BindingSet binder)
        {
            // 1. The stacks, and their pages
            m_density = host.Resources!.DisplayMetrics!.Density;
            m_horizontal = root.FindViewById<PageStack>(Resource.Id.demo_page_stack_horizontal)!;
            m_vertical = root.FindViewById<PageStack>(Resource.Id.demo_page_stack_vertical)!;
            m_few = root.FindViewById<PageStack>(Resource.Id.demo_page_stack_few)!;
            for (int index = 0; index < kHorizontalPageCount; ++index)
            {
                m_horizontal.Children.Add(_MakePage(host, $"Page {index + 1}", index, m_density));
            }

            for (int index = 0; index < kVerticalPageCount; ++index)
            {
                m_vertical.Children.Add(_MakePage(host, $"Card {index + 1}", index, m_density));
            }

            m_selectedIndexLabel = root.FindViewById<TextView>(Resource.Id.demo_page_stack_selected_index)!;
            m_horizontal.SelectedIndexChanged += this.OnHorizontalSelectedIndexChanged;
            this.UpdateSelectedIndexLabel();

            // 2. The sliders, each with the label that shows its value
            m_transition = _Knob(Resource.Id.demo_page_stack_transition, Resource.Id.demo_page_stack_transition_label, "TransitionDuration", "ms");
            m_peek = _Knob(Resource.Id.demo_page_stack_peek, Resource.Id.demo_page_stack_peek_label, "PagePeek", "dp");
            m_spacing = _Knob(Resource.Id.demo_page_stack_spacing, Resource.Id.demo_page_stack_spacing_label, "PageSpacing", "dp");
            m_maxLength = _Knob(Resource.Id.demo_page_stack_button_max_length, Resource.Id.demo_page_stack_button_max_length_label, "ProgressionButtonMaxLength (0 runs the full length)", "dp");
            m_edgeMargin = _Knob(Resource.Id.demo_page_stack_button_edge_margin, Resource.Id.demo_page_stack_button_edge_margin_label, "ProgressionButtonEdgeMargin", "dp");
            m_contentMargin = _Knob(Resource.Id.demo_page_stack_button_content_margin, Resource.Id.demo_page_stack_button_content_margin_label, "ProgressionButtonContentMargin (end pages)", "dp");
            m_paddingSides = _Knob(Resource.Id.demo_page_stack_button_padding_sides, Resource.Id.demo_page_stack_button_padding_sides_label, "ProgressionButtonPadding, left and right", "dp");
            m_paddingEnds = _Knob(Resource.Id.demo_page_stack_button_padding_ends, Resource.Id.demo_page_stack_button_padding_ends_label, "ProgressionButtonPadding, top and bottom", "dp");
            m_cornerRadius = _Knob(Resource.Id.demo_page_stack_button_corner_radius, Resource.Id.demo_page_stack_button_corner_radius_label, "ProgressionButtonCornerRadius", "dp");
            foreach (Knob knob in m_knobs)
            {
                knob.Slider.ProgressChanged += this.OnKnobChanged;
            }

            // 3. The checkboxes and the accent
            m_showDotsCheck = _Check(Resource.Id.demo_page_stack_show_dots);
            m_showPageCountCheck = _Check(Resource.Id.demo_page_stack_show_page_count);
            m_swipeCheck = _Check(Resource.Id.demo_page_stack_swipe);
            m_customContentCheck = _Check(Resource.Id.demo_page_stack_button_custom_content);
            m_ghostCheck = _Check(Resource.Id.demo_page_stack_button_ghost);
            m_accentCheck = _Check(Resource.Id.demo_page_stack_button_accent);
            foreach (CheckBox check in m_checks)
            {
                check.CheckedChange += this.OnCheckChanged;
            }

            m_accentColor = root.FindViewById<ColorEditIngressControl>(Resource.Id.demo_page_stack_button_accent_color)!;
            m_accentColor.EditColorChanged += this.OnAccentColorChanged;

            // The custom content is drawn in the page's own text color, so it reads in light and dark alike
            m_captionColor = new Color(root.FindViewById<TextView>(Resource.Id.demo_page_stack_knobs_header)!.CurrentTextColor);
            this.ApplyKnobs();

            Knob _Knob (int sliderId, int labelId, string name, string unit)
            {
                var knob = new Knob(root.FindViewById<SeekBar>(sliderId)!, root.FindViewById<TextView>(labelId)!, name, unit);
                m_knobs.Add(knob);
                return knob;
            }

            CheckBox _Check (int id)
            {
                CheckBox check = root.FindViewById<CheckBox>(id)!;
                m_checks.Add(check);
                return check;
            }
        }

        public override void Unbind ()
        {
            if (m_horizontal != null)
            {
                m_horizontal.SelectedIndexChanged -= this.OnHorizontalSelectedIndexChanged;
            }

            foreach (Knob knob in m_knobs)
            {
                knob.Slider.ProgressChanged -= this.OnKnobChanged;
            }

            foreach (CheckBox check in m_checks)
            {
                check.CheckedChange -= this.OnCheckChanged;
            }

            if (m_accentColor != null)
            {
                m_accentColor.EditColorChanged -= this.OnAccentColorChanged;
            }

            m_knobs.Clear();
            m_checks.Clear();
            m_horizontal = null;
            m_vertical = null;
            m_few = null;
            m_showDotsCheck = null;
            m_showPageCountCheck = null;
            m_swipeCheck = null;
            m_customContentCheck = null;
            m_ghostCheck = null;
            m_accentCheck = null;
            m_accentColor = null;
            m_transition = null;
            m_peek = null;
            m_spacing = null;
            m_maxLength = null;
            m_edgeMargin = null;
            m_contentMargin = null;
            m_paddingSides = null;
            m_paddingEnds = null;
            m_cornerRadius = null;
            m_selectedIndexLabel = null;
        }

        private void OnHorizontalSelectedIndexChanged (object? sender, EventArgs e) => this.UpdateSelectedIndexLabel();

        private void OnKnobChanged (object? sender, SeekBar.ProgressChangedEventArgs e) => this.ApplyKnobs();

        private void OnCheckChanged (object? sender, CompoundButton.CheckedChangeEventArgs e) => this.ApplyKnobs();

        private void OnAccentColorChanged (object? sender, EventArgs<ColorArgb> e) => this.ApplyKnobs();

        // Every slider and checkbox turns all three stacks, and the slider labels show their values
        private void ApplyKnobs ()
        {
            if ((m_horizontal == null) || (m_vertical == null) || (m_few == null) || (m_cornerRadius == null) || (m_accentColor == null))
            {
                return;
            }

            foreach (Knob knob in m_knobs)
            {
                knob.ShowValue();
            }

            int paddingSides = this.ToPixels(m_paddingSides!.Value);
            int paddingEnds = this.ToPixels(m_paddingEnds!.Value);
            Color? accent = m_accentCheck!.Checked ? m_accentColor.EditColor.ToAndroidColor() : null;
            foreach (PageStack stack in new[] { m_horizontal, m_vertical, m_few })
            {
                stack.ShowDots = m_showDotsCheck!.Checked;
                stack.ShowPageCount = m_showPageCountCheck!.Checked;
                stack.IsSwipeEnabled = m_swipeCheck!.Checked;
                stack.TransitionDuration = TimeSpan.FromMilliseconds(m_transition!.Value);
                stack.PagePeek = this.ToPixels(m_peek!.Value);
                stack.PageSpacing = this.ToPixels(m_spacing!.Value);
                stack.ProgressionButtonMaxLength = this.ToPixels(m_maxLength!.Value);
                stack.ProgressionButtonEdgeMargin = this.ToPixels(m_edgeMargin!.Value);
                stack.ProgressionButtonContentMargin = this.ToPixels(m_contentMargin!.Value);
                stack.ProgressionButtonPadding = new Rect(paddingSides, paddingEnds, paddingSides, paddingEnds);
                stack.ProgressionButtonCornerRadius = this.ToPixels(m_cornerRadius.Value);
                stack.ProgressionButtonIsGhost = m_ghostCheck!.Checked;
                stack.ProgressionButtonPropagatedAccentColor = accent;

                // A drawable has one view to redraw at a time, so each button gets its own, made once
                if (m_customContentCheck!.Checked)
                {
                    stack.BackButtonContent ??= this.MakeCaption("Back");
                    stack.ForwardButtonContent ??= this.MakeCaption("Next");
                }
                else
                {
                    stack.BackButtonContent = null;
                    stack.ForwardButtonContent = null;
                }
            }
        }

        private void UpdateSelectedIndexLabel ()
        {
            if ((m_selectedIndexLabel != null) && (m_horizontal != null))
            {
                m_selectedIndexLabel.Text = $"SelectedIndexChanged, SelectedIndex: {m_horizontal.SelectedIndex}";
            }
        }

        private int ToPixels (int dp) => (int)Math.Round(dp * m_density);

        private Drawable MakeCaption (string text)
        {
            const float kCaptionTextSizeDp = 11f;
            return new CaptionDrawable(text, m_captionColor, kCaptionTextSizeDp * m_density);
        }

        // A page: a rounded tint with its name in the middle
        private static View _MakePage (MainActivity host, string text, int index, float density)
        {
            const int kTintAlpha = 0x88;
            const int kTintGreen = 0x90;
            const int kTintBlue = 0xC8;
            const float kCornerRadiusDp = 6f;
            int tint = 70 + ((index * 37) % 150);

            var background = new GradientDrawable();
            background.SetColor(Color.Argb(kTintAlpha, tint, kTintGreen, kTintBlue));
            background.SetCornerRadius(kCornerRadiusDp * density);
            return new TextView(host) { Text = text, Gravity = GravityFlags.Center, Background = background };
        }

        // ===========[ Subclasses/structs ]====================================
        // One slider, the label over it, and how the label names its value
        private sealed record Knob (SeekBar Slider, TextView Label, string Name, string Unit)
        {
            public int Value => this.Slider.Progress;

            public void ShowValue () => this.Label.Text = $"{this.Name}: {this.Slider.Progress} {this.Unit}";
        }

        // Custom progression button content: a word, drawn at its own size, faded while its button is disabled. A drawable
        //  stands in for WinUI3's content and template, since Android has no data templates.
        private sealed class CaptionDrawable : Drawable
        {
            private const int kDisabledAlpha = 0x66;

            private readonly Paint m_paint = new Paint(PaintFlags.AntiAlias);
            private readonly string m_text;
            private readonly int m_width;
            private readonly int m_height;
            private readonly float m_baseline;
            private readonly int m_restAlpha;

            public CaptionDrawable (string text, Color color, float textSize)
            {
                m_text = text;
                m_paint.Color = color;
                m_paint.TextSize = textSize;
                m_paint.FakeBoldText = true;
                m_restAlpha = color.A;
                Paint.FontMetrics? metrics = m_paint.GetFontMetrics();
                float ascent = -(metrics?.Ascent ?? 0f);
                float descent = metrics?.Descent ?? 0f;
                m_width = (int)Math.Ceiling(m_paint.MeasureText(text));
                m_height = (int)Math.Ceiling(ascent + descent);
                m_baseline = ascent;
            }

            public override int IntrinsicWidth => m_width;

            public override int IntrinsicHeight => m_height;

            public override bool IsStateful => true;

            public override int Opacity => (int)Format.Translucent;

            public override void Draw (Canvas canvas)
            {
                Rect bounds = this.Bounds;
                canvas.DrawText(m_text, bounds.Left, bounds.Top + m_baseline, m_paint);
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

            protected override bool OnStateChange (int[]? state)
            {
                bool isEnabled = (state != null) && Array.IndexOf(state, Android.Resource.Attribute.StateEnabled) >= 0;
                int alpha = isEnabled ? m_restAlpha : Math.Min(m_restAlpha, kDisabledAlpha);
                if (m_paint.Alpha == alpha)
                {
                    return false;
                }

                m_paint.Alpha = alpha;
                this.InvalidateSelf();
                return true;
            }
        }
    }
}
