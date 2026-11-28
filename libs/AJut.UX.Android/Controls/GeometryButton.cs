namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using Android.Content;
    using Android.Content.Res;
    using Android.Runtime;
    using Android.Util;

    /// <summary>
    /// A button whose shape is a path. It is now <see cref="AJutButton"/> with a <see cref="AJutButton.CustomShape"/>; this
    /// stays so existing layouts and code keep working, and goes at the next major version. Its members map onto the new
    /// ones: <see cref="BackgroundGeometry"/> is the custom shape as markup, <see cref="GeometryStretch"/> its stretch, and
    /// <see cref="TraceThickness"/> its outline, which it keeps at none unless given one, as it always has, where an
    /// AJutButton's shape outline follows its border thickness. The layout attributes ajutBackgroundGeometry,
    /// ajutGeometryStretch and ajutTraceThickness still set them.
    /// </summary>
    [Obsolete("GeometryButton is now AJutButton with CustomShape (PathMarkup.Parse of the markup), CustomShapeStretch and CustomShapeOutlineThickness, or ajutCustomShape and its kin in a layout. Use AJutButton.")]
    [Register("ajut.ux.controls.GeometryButton")]
    public class GeometryButton : AJutButton
    {
        private string? m_backgroundGeometry;

        // ===========[ Setup/Construction/Teardown ]===================================
        public GeometryButton (Context context) : base(context)
        {
            this.Initialize(context, null);
        }

        public GeometryButton (Context context, IAttributeSet? attrs) : base(context, attrs)
        {
            this.Initialize(context, attrs);
        }

        public GeometryButton (Context context, IAttributeSet? attrs, int defStyleAttr) : base(context, attrs, defStyleAttr)
        {
            this.Initialize(context, attrs);
        }

        protected GeometryButton (IntPtr javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
        }

        // ===========[ Properties ]===================================
        /// <summary>
        /// The button's shape, as path markup. Null or empty draws no shape. Markup that does not parse draws no shape
        /// either, and logs why. The same shape as <see cref="AJutButton.CustomShape"/>, kept as the markup it was given.
        /// </summary>
        public string? BackgroundGeometry
        {
            get => m_backgroundGeometry;
            set
            {
                m_backgroundGeometry = value;
                this.CustomShape = AJutButtonCore.ParseShape(value, nameof(GeometryButton));
            }
        }

        /// <summary>The thickness of the trace around the shape, in pixels. Zero (the default) draws no trace.</summary>
        public float TraceThickness
        {
            get => this.CustomShapeOutlineThickness ?? 0f;
            set => this.CustomShapeOutlineThickness = Math.Max(0f, value);
        }

        /// <summary>How the shape is fitted into the button. Defaults to UniformToFill.</summary>
        public ePathStretch GeometryStretch
        {
            get => this.CustomShapeStretch;
            set => this.CustomShapeStretch = value;
        }

        // ===========[ Helper Methods ]===================================
        private void Initialize (Context context, IAttributeSet? attrs)
        {
            // A GeometryButton with no shape it can read draws only its text, and takes touches across its whole box
            // whatever its shape, as it always has
            this.IsShapeOnly = true;
            this.TakesWholeBox = true;
            float traceThickness = 0f;
            if (attrs != null)
            {
                using TypedArray values = context.ObtainStyledAttributes(attrs, Resource.Styleable.AJutGeometryButton);
                if (values.HasValue(Resource.Styleable.AJutGeometryButton_ajutBackgroundGeometry))
                {
                    this.BackgroundGeometry = values.GetString(Resource.Styleable.AJutGeometryButton_ajutBackgroundGeometry);
                }

                if (values.HasValue(Resource.Styleable.AJutGeometryButton_ajutGeometryStretch))
                {
                    this.CustomShapeStretch = (ePathStretch)values.GetInt(Resource.Styleable.AJutGeometryButton_ajutGeometryStretch, (int)ePathStretch.UniformToFill);
                }

                traceThickness = values.GetDimension(Resource.Styleable.AJutGeometryButton_ajutTraceThickness, 0f);
                values.Recycle();
            }

            // A GeometryButton has always drawn no trace until given one, so its outline does not follow the border
            if ((traceThickness > 0f) || !this.CustomShapeOutlineThickness.HasValue)
            {
                this.CustomShapeOutlineThickness = traceThickness;
            }
        }
    }
}
