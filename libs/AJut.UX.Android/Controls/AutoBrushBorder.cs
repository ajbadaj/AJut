namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;
    using Android.Content;
    using Android.Content.Res;
    using Android.Graphics.Drawables;
    using Android.Runtime;
    using Android.Util;
    using Android.Views;
    using Android.Widget;
    using AndroidColor = Android.Graphics.Color;

    /// <summary>
    /// A container for pills, chips and badges that colors itself from its <see cref="SurfaceColor"/>: the border color,
    /// and the text and icon colors of the views inside, are derived from it the way an accented AJutButton derives its resting
    /// look (<see cref="AutoBrushBorderRules.TryDerive"/>), so a pill of any color stays readable. It hosts one content
    /// view (<see cref="Content"/>, or the child a layout gives it), or a single label made for it by <see cref="Text"/>,
    /// which is the common pill. It has the AJut buttons' corner radius and border thickness, and the view's own
    /// padding around the content.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Android has no foreground that flows down to the views inside, so the border sets it on them: every TextView in
    /// its content has its text color set, and every ImageView its image tint. A Button (which paints its own states)
    /// and a nested AutoBrushBorder (which colors its own content) are left alone. That overwrites
    /// whatever colors those views had. It happens whenever the surface color, the border thickness or the content
    /// changes, and on a night mode switch the activity handles itself. A view added deeper inside the content later
    /// (inside a layout that is the content) is reached on the next of those, or at once by calling <see cref="Rederive"/>.
    /// </para>
    /// <para>
    /// The surface is the border's own background drawable, so <see cref="SurfaceColor"/> colors it: setting Background
    /// or calling SetBackgroundColor replaces that drawable and the derived border with it. Until a surface color is set
    /// it uses the AJut accent with the AJut theme loaded, and the system accent without it. A fully transparent surface color leaves nothing to
    /// derive from, so it draws no border and gives the content the standard button text color.
    /// </para>
    /// <para>
    /// In a layout, android:text, ajutSurfaceColor, ajutCornerRadius and ajutBorderThickness set the four. With no
    /// padding of its own it pads its content 8dp across and 2dp down, the WinUI3 AutoBrushBorder's padding.
    /// </para>
    /// </remarks>
    [Register("ajut.ux.controls.AutoBrushBorder")]
    public class AutoBrushBorder : FrameLayout
    {
        private const float kDefaultPaddingHorizontalDp = 8f;
        private const float kDefaultPaddingVerticalDp = 2f;

        private readonly GradientDrawable m_surface = new GradientDrawable();
        private AndroidColor m_surfaceColor;
        private bool m_isSurfaceColorSet;
        private int m_borderThickness;
        private TextView? m_label;
        private bool m_isInitialized;

        // ===========[ Setup/Construction/Teardown ]===================================
        public AutoBrushBorder (Context context) : base(context)
        {
            this.Initialize(context, null);
        }

        public AutoBrushBorder (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
            this.Initialize(context, attrs);
        }

        public AutoBrushBorder (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
            this.Initialize(context, attrs);
        }

        protected AutoBrushBorder (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
        }

        // ===========[ Properties ]===================================
        /// <summary>
        /// The color the border fills with, and derives its border and content colors from. Until it is set, the AJut
        /// accent with the AJut theme loaded, and the system accent without it. Fully transparent means nothing to derive from: no border, and the standard button text color.
        /// </summary>
        public AndroidColor SurfaceColor
        {
            get => m_surfaceColor;
            set
            {
                m_surfaceColor = value;
                m_isSurfaceColorSet = true;
                this.Rederive();
            }
        }

        /// <summary>The corner radius, in pixels. Defaults to the AJut buttons' 4dp; the ajutCornerRadius XML attribute sets it from a layout.</summary>
        public float CornerRadius
        {
            get => m_surface.CornerRadius;
            set => m_surface.SetCornerRadius(value);
        }

        /// <summary>The border's thickness, in pixels. Defaults to the AJut buttons' 1dp; the ajutBorderThickness XML attribute sets it from a layout.</summary>
        public int BorderThickness
        {
            get => m_borderThickness;
            set
            {
                m_borderThickness = value;
                this.Rederive();
            }
        }

        /// <summary>
        /// The one view the border hosts, its first child. Setting it replaces every child; a view with no layout params
        /// of its own is centered at its natural size. Its text and icon colors are set by the border (see the remarks).
        /// </summary>
        public View? Content
        {
            get => this.ChildCount > 0 ? this.GetChildAt(0) : null;
            set
            {
                this.RemoveAllViews();
                if (value == null)
                {
                    return;
                }

                if (value.LayoutParameters == null)
                {
                    this.AddView(value, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.WrapContent, ViewGroup.LayoutParams.WrapContent, GravityFlags.Center));
                }
                else
                {
                    this.AddView(value);
                }
            }
        }

        /// <summary>
        /// The text of a label the border makes and hosts as its <see cref="Content"/>, for the common pill. Setting it
        /// puts that label back as the content if other content replaced it. Null while the content is anything else.
        /// </summary>
        public string? Text
        {
            get => ((m_label != null) && (this.IndexOfChild(m_label) >= 0)) ? m_label.Text : null;
            set
            {
                m_label ??= new TextView(this.Context!);
                if (this.IndexOfChild(m_label) < 0)
                {
                    this.Content = m_label;
                }

                m_label.Text = value;
            }
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Derives the border and content colors from <see cref="SurfaceColor"/> again, and sets the content colors on
        /// every text and icon view in the content. It runs on its own when the surface color, the border thickness or
        /// the content changes; call it after adding views deeper inside the content.
        /// </summary>
        public void Rederive ()
        {
            if (!m_isInitialized)
            {
                return;
            }

            ColorArgb foreground;
            if (AutoBrushBorderRules.TryDerive(new[] { m_surfaceColor.ToColorArgb() }, out SurfaceStateColors derived))
            {
                m_surface.SetColor(m_surfaceColor);
                m_surface.SetStroke(m_borderThickness, derived.Border.ToAndroidColor());
                foreground = derived.Foreground;
            }
            else
            {
                m_surface.SetColor(AndroidColor.Transparent);
                m_surface.SetStroke(0, AndroidColor.Transparent);
                foreground = ThemeColors.Resolve(this.Context!, AJutButtonCore.kButtonForeground);
            }

            // How the foreground reaches the content: WinUI3 and WPF inherit Foreground down from the border's content
            // presenter to every text element and icon inside, so a pill's text takes the derived color for free. Android
            // has no inherited foreground: a TextView's text color is its own (android:textColor, or the theme's
            // textColorPrimary as it was made), and so is an ImageView's tint. The alternatives each fall short here:
            //  - A theme overlay (a ContextThemeWrapper setting textColorPrimary) only reaches views made through that
            //    context, and each view reads it once as it is made, so it cannot follow a surface color set later. It is
            //    also a style resource, fixed at build time, where the derived color is only known at run time.
            //  - A color only AJut views read would leave the stock TextView, the usual pill content, untouched.
            // So the border walks its content and sets the color on each view: SetTextColor on every TextView, and the
            // image tint on every ImageView, which tints in SRC_IN mode and so draws the icon's shape in the derived
            // color, the way a WinUI3 icon element takes its foreground. A layout inside is walked into, so a row of an
            // icon and a label works. This is right for single-color content, the whole point of a pill. It is wrong for
            // content that must keep its own colors (a full color image, a control that paints its own states): host
            // that beside the border rather than inside it, since anything inside is overwritten on every re-derive.
            // Direct children are caught as they are added (OnViewAdded); deeper ones are not watched, since watching
            // every nested layout's hierarchy means hooking each one and unhooking it as it leaves, so they are reached
            // on the next re-derive or a call to Rederive.
            _ApplyForeground(this, foreground.ToAndroidColor());
        }

        public override void OnViewAdded (View? child)
        {
            base.OnViewAdded(child);
            this.Rederive();
        }

        // A night mode switch the activity handles itself (configChanges="uiMode") reaches the view here instead of
        // recreating it. The default accent and the standard text color both have a light and a dark tone, so re-derive.
        protected override void OnConfigurationChanged (Configuration? newConfig)
        {
            base.OnConfigurationChanged(newConfig);
            if (!m_isSurfaceColorSet)
            {
                m_surfaceColor = AJutButtonCore.FindDefaultAccent(this.Context!);
            }

            this.Rederive();
        }

        // ===========[ Helper Methods ]===================================
        private void Initialize (Context context, IAttributeSet? attrs)
        {
            DisplayMetrics? metrics = context.Resources?.DisplayMetrics;
            float cornerRadius = TypedValue.ApplyDimension(ComplexUnitType.Dip, AJutButtonCore.kDefaultCornerRadiusDp, metrics);
            float borderThickness = TypedValue.ApplyDimension(ComplexUnitType.Dip, AJutButtonCore.kDefaultBorderThicknessDp, metrics);
            bool hasOwnPadding = false;
            string? text = null;

            m_surfaceColor = AJutButtonCore.FindDefaultAccent(context);
            if (attrs != null)
            {
                using TypedArray values = context.ObtainStyledAttributes(attrs, Resource.Styleable.AJutAutoBrushBorder);
                text = values.GetString(Resource.Styleable.AJutAutoBrushBorder_android_text);
                if (values.HasValue(Resource.Styleable.AJutAutoBrushBorder_ajutSurfaceColor))
                {
                    m_surfaceColor = new AndroidColor(values.GetColor(Resource.Styleable.AJutAutoBrushBorder_ajutSurfaceColor, 0));
                    m_isSurfaceColorSet = true;
                }

                cornerRadius = values.GetDimension(Resource.Styleable.AJutAutoBrushBorder_ajutCornerRadius, cornerRadius);
                borderThickness = values.GetDimension(Resource.Styleable.AJutAutoBrushBorder_ajutBorderThickness, borderThickness);
                hasOwnPadding = values.HasValue(Resource.Styleable.AJutAutoBrushBorder_android_padding)
                    || values.HasValue(Resource.Styleable.AJutAutoBrushBorder_android_paddingHorizontal)
                    || values.HasValue(Resource.Styleable.AJutAutoBrushBorder_android_paddingVertical)
                    || values.HasValue(Resource.Styleable.AJutAutoBrushBorder_android_paddingLeft)
                    || values.HasValue(Resource.Styleable.AJutAutoBrushBorder_android_paddingTop)
                    || values.HasValue(Resource.Styleable.AJutAutoBrushBorder_android_paddingRight)
                    || values.HasValue(Resource.Styleable.AJutAutoBrushBorder_android_paddingBottom)
                    || values.HasValue(Resource.Styleable.AJutAutoBrushBorder_android_paddingStart)
                    || values.HasValue(Resource.Styleable.AJutAutoBrushBorder_android_paddingEnd);
                values.Recycle();
            }

            m_surface.SetCornerRadius(cornerRadius);
            m_borderThickness = (int)Math.Round(borderThickness);
            this.Background = m_surface;
            if (!hasOwnPadding)
            {
                int horizontal = (int)Math.Round(TypedValue.ApplyDimension(ComplexUnitType.Dip, kDefaultPaddingHorizontalDp, metrics));
                int vertical = (int)Math.Round(TypedValue.ApplyDimension(ComplexUnitType.Dip, kDefaultPaddingVerticalDp, metrics));
                this.SetPadding(horizontal, vertical, horizontal, vertical);
            }

            if (text != null)
            {
                this.Text = text;
            }

            m_isInitialized = true;
            this.Rederive();
        }

        private static void _ApplyForeground (ViewGroup group, AndroidColor color)
        {
            for (int index = 0; index < group.ChildCount; ++index)
            {
                switch (group.GetChildAt(index))
                {
                    // A button paints its own states, and a nested border colors its own content
                    case Button:
                    case AutoBrushBorder:
                        break;

                    case TextView textView:
                        textView.SetTextColor(color);
                        break;

                    case ImageView imageView:
                        imageView.ImageTintList = ColorStateList.ValueOf(color);
                        break;

                    case ViewGroup inner:
                        _ApplyForeground(inner, color);
                        break;
                }
            }
        }
    }
}
