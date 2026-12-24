namespace AJut.UX.Theming
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.Versioning;
    using AJut.UX.Controls;
    using AJut.UX.Helpers;
    using Android.Content;
    using Android.Content.Res;
    using Android.Graphics.Drawables;
    using Android.Views;
    using Android.Widget;

    /// <summary>
    /// Gives Android's own widgets the AJut palette at runtime: every CheckBox, RadioButton, Switch, Spinner, plain Button
    /// and EditText under a view. It is the part of the AJut look a style can't carry. Theme.AJut (in this package's
    /// resources) gives them the accent and follows light and dark by itself, since a light or dark switch recreates the
    /// activity; what Android only knows as the app runs, the AJut theme on or off (<see cref="ThemeColors.IsThemeLoaded"/>)
    /// and its touch palettes (<see cref="ThemeColors.UsesTouchVariant"/>), only code can follow. This also covers an app
    /// whose activities keep a theme of their own.
    /// </summary>
    /// <remarks>
    /// <see cref="AppThemeManager"/> runs it on each activity it gives a theme to, as the activity starts. Views added
    /// after that (a list's rows, a dialog's content) are an app's to run it on. With no AJut theme loaded it leaves every
    /// widget as it is. AJut's own controls paint themselves, and so does a class an app makes from one, so it never goes
    /// inside one: an EnumComboBox's Spinner keeps EnumComboBox's look. The exception is a class an app makes from one of
    /// AJut's panels (AutoGrid, SimpleWrapPanel, AutoBrushBorder, UIElementRepeater), since what is in it is the app's. Nor
    /// does it go inside a SearchView or one of Android's pickers, whose insides are their own.
    ///
    /// A Button or EditText with a background of another kind than the theme gives one (a color, a shape), with a background
    /// tint, or with no background, keeps it, and its text color. A borderless button, or one with a ripple of the app's own,
    /// can't be told from a plain one and is painted. A MaterialButton reports its own fill as a background tint, so it keeps
    /// Google's look.
    ///
    /// Run again, it paints what it painted before in the palette of the moment. Whatever the app has changed since stays as
    /// the app set it: a text color alone, or the whole of a button or text field that was given another background or a
    /// background tint. So it doesn't undo an app's change: a list that colors a row as it binds it sets the color both ways.
    /// An activity that handles a light or dark switch itself runs it from its OnConfigurationChanged, since
    /// <see cref="AppThemeManager"/> next does as the activity starts again.
    ///
    /// The keys are <see cref="MobileLook.StockControls"/>'s, the stock keys WinUI3 gives the same
    /// parts. A Spinner's open list takes the AJut fill; its items' text is the item layout's, which follows the
    /// activity's theme.
    /// </remarks>
    public static class StockControlTint
    {
        // ===========[ Public Interface Methods ]===================================
        /// <summary>Tints every stock CheckBox, RadioButton, Switch, Spinner, plain Button and EditText under <paramref name="root"/>, itself included</summary>
        public static void Apply (View root)
        {
            Context? context = root.Context;
            if (!ThemeColors.IsThemeLoaded || (context == null))
            {
                return;
            }

            Walk(root, new Tints(context));
        }

        /// <summary>
        /// Gives a plain button an AJut control makes for itself (a PropertyGrid button row) the face <see cref="Apply"/>
        /// gives an app's, with the AJut theme loaded. Apply never reaches inside an AJut control, so the control asks.
        /// </summary>
        internal static void ApplyToOwnButton (Button button)
        {
            if (ThemeColors.IsThemeLoaded && (button.Context != null))
            {
                new Tints(button.Context).RestyleButton(button);
            }
        }

        /// <summary>The text field counterpart of <see cref="ApplyToOwnButton"/> (a PropertyGrid string editor)</summary>
        internal static void ApplyToOwnTextField (EditText field)
        {
            if (ThemeColors.IsThemeLoaded && (field.Context != null))
            {
                new Tints(field.Context).RestyleTextField(field);
            }
        }

        // ===========[ Helper Methods ]===================================
        private static void Walk (View view, Tints tints)
        {
            if (PaintsItsOwnInsides(view))
            {
                return;
            }

            Tint(view, tints);

            if (view is ViewGroup group)
            {
                for (int index = 0; index < group.ChildCount; ++index)
                {
                    View? child = group.GetChildAt(index);
                    if (child != null)
                    {
                        Walk(child, tints);
                    }
                }
            }
        }

        // An AJut control, or a class an app made from one, and Android's own controls that are made of other widgets
        private static bool PaintsItsOwnInsides (View view)
        {
            if ((view is SearchView or NumberPicker or DatePicker or TimePicker)
                || (view.GetType().Assembly == typeof(StockControlTint).Assembly))
            {
                return true;
            }

            // An app's own kind of AJut panel: the panel only arranges what the app puts in it
            if (view is AutoGrid or SimpleWrapPanel or AutoBrushBorder or UIElementRepeater)
            {
                return false;
            }

            for (Type? type = view.GetType(); type != null; type = type.BaseType)
            {
                if (type.Assembly == typeof(StockControlTint).Assembly)
                {
                    return true;
                }
            }

            return false;
        }

        // Tints the widget itself, when it is one of the kinds this knows and has no background of its own
        private static void Tint (View view, Tints tints)
        {
            switch (view)
            {
                case Switch toggle:
                    GivePart(toggle, Resource.Id.ajut_stock_tint_thumb, () => toggle.ThumbTintList, () => toggle.ThumbTintList = tints.SwitchThumb);
                    GivePart(toggle, Resource.Id.ajut_stock_tint_track, () => toggle.TrackTintList, () => toggle.TrackTintList = tints.SwitchTrack);
                    break;

                case CheckBox check:
                    GivePart(check, Resource.Id.ajut_stock_tint_button_tint, () => check.ButtonTintList, () => check.ButtonTintList = tints.CheckBox);
                    break;

                case RadioButton radio:
                    GivePart(radio, Resource.Id.ajut_stock_tint_button_tint, () => radio.ButtonTintList, () => radio.ButtonTintList = tints.RadioButton);
                    break;

                case Spinner spinner:
                    GivePart(spinner, Resource.Id.ajut_stock_tint_background_tint, () => spinner.BackgroundTintList, () => spinner.BackgroundTintList = tints.SpinnerArrow);
                    GivePart(spinner, Resource.Id.ajut_stock_tint_popup, () => spinner.PopupBackground, () => spinner.SetPopupBackgroundDrawable(new ColorDrawable(tints.SpinnerPopupBackground)));
                    break;

                case EditText field when tints.TakesAJutBackground(field):
                    tints.RestyleTextField(field);
                    break;

                // Any other check-style button (a ToggleButton) keeps its own look; only a plain button is a button face
                case CompoundButton:
                    break;

                case Button button when tints.TakesAJutBackground(button):
                    tints.RestyleButton(button);
                    break;
            }
        }

        // Gives a widget one part of the AJut look, and keeps what it gave in a tag on the widget. The next time, a part that
        // is still what this gave takes the new palette, and any other is one the app has set since, which stays.
        private static void GivePart (View widget, int partTag, Func<Java.Lang.Object?> read, Action give)
        {
            if ((widget.GetTag(partTag) is Java.Lang.Object given) && !given.Equals(read()))
            {
                return;
            }

            give();
            widget.SetTag(partTag, read());
        }

        // ===========[ Subclasses/structs ]===================================
        // Every tint a walk hands out, made once per walk for the context's light or dark. Each list goes from the most
        // particular state to the least, since a view takes the first that matches.
        private sealed class Tints
        {
            private static readonly int[] kDisabledChecked = new[] { -Android.Resource.Attribute.StateEnabled, Android.Resource.Attribute.StateChecked };
            private static readonly int[] kDisabled = new[] { -Android.Resource.Attribute.StateEnabled };
            private static readonly int[] kPressed = new[] { Android.Resource.Attribute.StatePressed };
            private static readonly int[] kHovered = new[] { Android.Resource.Attribute.StateHovered };
            private static readonly int[] kFocused = new[] { Android.Resource.Attribute.StateFocused };
            private static readonly int[] kChecked = new[] { Android.Resource.Attribute.StateChecked };
            private static readonly int[] kAny = Array.Empty<int>();

            private readonly Context m_context;

            // The class of the background a widget of each kind starts with, for each context (a layout can give a part of itself
            // a theme of its own) the walk has met
            private readonly Dictionary<StockKind, string?> m_stockBackgrounds = new Dictionary<StockKind, string?>();

            public Tints (Context context)
            {
                m_context = context;
                this.SwitchThumb = this.MakeChecked(MobileLook.StockControls.SwitchThumbOnDisabled, MobileLook.StockControls.SwitchThumbOffDisabled, null, MobileLook.StockControls.SwitchThumbOn, MobileLook.StockControls.SwitchThumbOff);
                this.SwitchTrack = this.MakeChecked(MobileLook.StockControls.SwitchTrackOnDisabled, MobileLook.StockControls.SwitchTrackOffDisabled, null, MobileLook.StockControls.SwitchTrackOn, MobileLook.StockControls.SwitchTrackOff);
                this.CheckBox = this.MakeChecked(MobileLook.StockControls.CheckBoxCheckedDisabled, MobileLook.StockControls.CheckBoxUncheckedDisabled, MobileLook.StockControls.CheckBoxPressed, MobileLook.StockControls.CheckBoxChecked, MobileLook.StockControls.CheckBoxUnchecked);
                this.RadioButton = this.MakeChecked(MobileLook.StockControls.RadioButtonCheckedDisabled, MobileLook.StockControls.RadioButtonUncheckedDisabled, MobileLook.StockControls.RadioButtonPressed, MobileLook.StockControls.RadioButtonChecked, MobileLook.StockControls.RadioButtonUnchecked);
                this.SpinnerArrow = ColorStateList.ValueOf(this.Resolve(MobileLook.StockControls.SpinnerArrow));
                this.SpinnerPopupBackground = this.Resolve(MobileLook.StockControls.SpinnerPopupBackground);
                this.ButtonText = new ColorStateList(
                    new[] { kDisabled, kPressed, kHovered, kAny },
                    new[]
                    {
                        this.Resolve(MobileLook.StockControls.ButtonForegroundDisabled).ToArgb(),
                        this.Resolve(MobileLook.StockControls.ButtonForegroundPressed).ToArgb(),
                        this.Resolve(MobileLook.StockControls.ButtonForegroundPointerOver).ToArgb(),
                        this.Resolve(MobileLook.StockControls.ButtonForeground).ToArgb(),
                    }
                );
                this.TextFieldText = new ColorStateList(
                    new[] { kDisabled, kFocused, kAny },
                    new[]
                    {
                        this.Resolve(MobileLook.StockControls.TextFieldForegroundDisabled).ToArgb(),
                        this.Resolve(MobileLook.StockControls.TextFieldForegroundFocused).ToArgb(),
                        this.Resolve(MobileLook.StockControls.TextFieldForeground).ToArgb(),
                    }
                );
            }

            public ColorStateList SwitchThumb { get; }

            public ColorStateList SwitchTrack { get; }

            public ColorStateList CheckBox { get; }

            public ColorStateList RadioButton { get; }

            public ColorStateList SpinnerArrow { get; }

            public Android.Graphics.Color SpinnerPopupBackground { get; }

            public ColorStateList ButtonText { get; }

            public ColorStateList TextFieldText { get; }

            /// <summary>
            /// Whether a Button or EditText is this one's to paint: it still has the background this gave it, or before that
            /// the theme's own, and the app has put no background tint over it. A tint colors whatever is under it, so AJut's
            /// face would show every state in the one color.
            /// </summary>
            public bool TakesAJutBackground (TextView view)
            {
                if (view.BackgroundTintList != null)
                {
                    return false;
                }

                return (view.GetTag(Resource.Id.ajut_stock_tint_background) is Java.Lang.Object given)
                    ? given.Equals(view.Background)
                    : this.HasStockBackground(view);
            }

            /// <summary>
            /// Whether a Button or EditText may still have the background its theme gave it. Android has no way to ask where a
            /// background came from, and a theme's ripple is a new object in every widget, so this compares its class with the
            /// one on a widget made fresh in the same context. A flat color or a shape is told apart that way. A button with a
            /// ripple of the app's own is not, nor is a borderless one or a text field whose own background is an inset, so
            /// those are taken for the theme's.
            /// </summary>
            private bool HasStockBackground (TextView view)
            {
                if ((view.Background == null) || (view.Context == null))
                {
                    return false;
                }

                var kind = new StockKind(view.Context, view is EditText, view is AutoCompleteTextView);
                if (!m_stockBackgrounds.TryGetValue(kind, out string? stock))
                {
                    using TextView fresh = kind.IsAutoComplete ? new AutoCompleteTextView(kind.Context) : (kind.IsTextField ? new EditText(kind.Context) : new Button(kind.Context));
                    stock = fresh.Background?.Class?.Name;
                    m_stockBackgrounds.Add(kind, stock);
                }

                return view.Background.Class?.Name == stock;
            }

            /// <summary>
            /// Gives a text field the normal AJut text box, as WPF's TextBox style draws it: the text box fill in an
            /// outline that takes the highlight while the field has focus, and the bright highlight under a mouse or
            /// stylus, which wins over focus. The caret takes the text color where Android lets it be set apart from the
            /// selection, which stays Theme.AJut's.
            /// </summary>
            /// <remarks>
            /// The stock background is an underline, and its padding puts nearly all the room under the text, where the
            /// line was, so in an outlined box the text sat against the top of the outline. The field keeps the stock
            /// padding's total, so it keeps its height, but shares it evenly above and below the text, with at least the
            /// outline and <see cref="MobileLook.StockControls.TextFieldVerticalPadding"/> on each side. That is done once: a
            /// field painted again keeps the padding it has.
            /// </remarks>
            public void RestyleTextField (EditText field)
            {
                var faces = new StateListDrawable();
                faces.AddState(kDisabled, this.MakeTextFieldFace(MobileLook.StockControls.TextFieldBorder));
                faces.AddState(kHovered, this.MakeTextFieldFace(MobileLook.StockControls.TextFieldBorderPointerOver));
                faces.AddState(kFocused, this.MakeTextFieldFace(MobileLook.StockControls.TextFieldBorderFocused));
                faces.AddState(kAny, this.MakeTextFieldFace(MobileLook.StockControls.TextFieldBorder));

                int left = field.PaddingLeft;
                int top = field.PaddingTop;
                int right = field.PaddingRight;
                int bottom = field.PaddingBottom;
                if (field.GetTag(Resource.Id.ajut_stock_tint_background) == null)
                {
                    int least = (int)Math.Round((MobileLook.StockControls.TextFieldBorderThickness + MobileLook.StockControls.TextFieldVerticalPadding) * this.Density);
                    top = Math.Max(least, (top + bottom) / 2);
                    bottom = top;
                }

                field.Background = faces;
                field.SetTag(Resource.Id.ajut_stock_tint_background, faces);
                field.SetPadding(left, top, right, bottom);
                GivePart(field, Resource.Id.ajut_stock_tint_text, () => field.TextColors, () => field.SetTextColor(this.TextFieldText));
                GivePart(field, Resource.Id.ajut_stock_tint_hint, () => field.HintTextColors, () => field.SetHintTextColor(this.Resolve(MobileLook.StockControls.TextFieldPlaceholder)));

                if (OperatingSystem.IsAndroidVersionAtLeast(29))
                {
                    this.GiveCaret(field);
                }
            }

            /// <summary>
            /// Gives a plain button an AJut button face for each state, as AJutButton paints one: the stock background is
            /// the platform's gray raised surface, which reads as a panel next to AJut's buttons rather than as a button.
            /// Like AJutButton, it shows a press with color rather than the stock lift, and keeps the padding the stock
            /// background carried. A drawable holds its state, so each button gets its own.
            /// </summary>
            public void RestyleButton (Button button)
            {
                var faces = new StateListDrawable();
                faces.AddState(kDisabled, this.MakeButtonFace(MobileLook.StockControls.ButtonBackgroundDisabled, MobileLook.StockControls.ButtonBorderDisabled));
                faces.AddState(kPressed, this.MakeButtonFace(MobileLook.StockControls.ButtonBackgroundPressed, MobileLook.StockControls.ButtonBorderPressed));
                faces.AddState(kHovered, this.MakeButtonFace(MobileLook.StockControls.ButtonBackgroundPointerOver, MobileLook.StockControls.ButtonBorderPointerOver));
                faces.AddState(kAny, this.MakeButtonFace(MobileLook.StockControls.ButtonBackground, MobileLook.StockControls.ButtonBorder));

                int left = button.PaddingLeft;
                int top = button.PaddingTop;
                int right = button.PaddingRight;
                int bottom = button.PaddingBottom;
                if (button.GetTag(Resource.Id.ajut_stock_tint_background) == null)
                {
                    button.StateListAnimator = null;
                }

                button.Background = faces;
                button.SetTag(Resource.Id.ajut_stock_tint_background, faces);
                button.SetPadding(left, top, right, bottom);
                GivePart(button, Resource.Id.ajut_stock_tint_text, () => button.TextColors, () => button.SetTextColor(this.ButtonText));

                // The stock background carried the platform's focus look, so the AJut one takes its place, as on AJutButton
                GivePart(button, Resource.Id.ajut_stock_tint_focus, () => button.Foreground, () => FocusVisual.Apply(button));
            }

            private float Density => m_context.Resources?.DisplayMetrics?.Density ?? 1f;

            // A text field goes on drawing the first caret drawable it was given: TextView keeps a later one, and hands it back
            // when asked, but its Editor only loads a caret while it has none. So a field painted again keeps its caret, and
            // that one changes color.
            // https://android.googlesource.com/platform/frameworks/base/+/refs/heads/main/core/java/android/widget/Editor.java
            [SupportedOSPlatform("android29.0")]
            private void GiveCaret (EditText field)
            {
                Android.Graphics.Color color = this.Resolve(MobileLook.StockControls.TextFieldCaret);
                if (field.GetTag(Resource.Id.ajut_stock_tint_caret) is GradientDrawable given)
                {
                    if (given.Equals(field.TextCursorDrawable))
                    {
                        given.SetColor(color);
                    }

                    return;
                }

                var caret = new GradientDrawable();
                caret.SetColor(color);
                caret.SetSize((int)Math.Round(MobileLook.StockControls.TextFieldCaretWidth * this.Density), 0);
                field.TextCursorDrawable = caret;
                field.SetTag(Resource.Id.ajut_stock_tint_caret, caret);
            }

            private GradientDrawable MakeButtonFace (string backgroundKey, string borderKey)
            {
                return this.MakeFace(backgroundKey, borderKey, MobileLook.StockControls.ButtonCornerRadius, MobileLook.StockControls.ButtonBorderThickness);
            }

            private GradientDrawable MakeTextFieldFace (string borderKey)
            {
                return this.MakeFace(MobileLook.StockControls.TextFieldBackground, borderKey, MobileLook.StockControls.TextFieldCornerRadius, MobileLook.StockControls.TextFieldBorderThickness);
            }

            // A rounded, outlined fill, the sizes in dp
            private GradientDrawable MakeFace (string backgroundKey, string borderKey, float cornerRadius, float borderThickness)
            {
                float density = this.Density;
                var face = new GradientDrawable();
                face.SetCornerRadius(cornerRadius * density);
                face.SetColor(this.Resolve(backgroundKey));
                face.SetStroke((int)Math.Round(borderThickness * density), this.Resolve(borderKey));
                return face;
            }

            // Disabled and checked, disabled, pressed (when the part has a pressed look), checked, then anything else
            private ColorStateList MakeChecked (string disabledChecked, string disabled, string? pressed, string isChecked, string normal)
            {
                if (pressed == null)
                {
                    return new ColorStateList(
                        new[] { kDisabledChecked, kDisabled, kChecked, kAny },
                        new[] { this.Resolve(disabledChecked).ToArgb(), this.Resolve(disabled).ToArgb(), this.Resolve(isChecked).ToArgb(), this.Resolve(normal).ToArgb() }
                    );
                }

                return new ColorStateList(
                    new[] { kDisabledChecked, kDisabled, kPressed, kChecked, kAny },
                    new[] { this.Resolve(disabledChecked).ToArgb(), this.Resolve(disabled).ToArgb(), this.Resolve(pressed).ToArgb(), this.Resolve(isChecked).ToArgb(), this.Resolve(normal).ToArgb() }
                );
            }

            // Every key here is a solid color in all four palettes (MobileLookTests checks it), and this only runs with the
            // theme loaded, so the literal only shows when an app has set one of the keys to a gradient, which has no one
            // color to give (ThemeColors.SetThemedGradient says which keys take one)
            private Android.Graphics.Color Resolve (string key)
            {
                const uint kNoOneColor = 0xFF808080;
                return ThemeColors.Resolve(m_context, ThemedColor.FromArgb(key, kNoOneColor, kNoOneColor)).ToAndroidColor();
            }

            private readonly record struct StockKind (Context Context, bool IsTextField, bool IsAutoComplete);
        }
    }
}
