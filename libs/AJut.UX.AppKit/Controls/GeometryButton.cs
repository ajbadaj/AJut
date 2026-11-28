namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using AppKit;
    using CoreGraphics;
    using Foundation;
    using ObjCRuntime;

    // ===========[ GeometryButton ]=============================================
    // The shipped shape button, kept so existing code builds and looks the same: an AJutButton
    // whose shape is CustomShape. Its members map onto AJutButton's (GeometryMarkup and Geometry
    // onto CustomShape, GeometryStretch onto CustomShapeStretch, TraceThickness onto
    // CustomShapeOutlineThickness), it draws no outline until given a TraceThickness, as it always
    // has, and it takes hits across its whole box, as it always has, where an AJutButton with a
    // custom shape takes them only inside it.
    [Obsolete("GeometryButton is now AJutButton with its CustomShape set. GeometryButton is removed at the next major version.")]
    public class GeometryButton : AJutButton
    {
        private string m_geometryMarkup;

        // ===========[ Setup/Construction/Teardown ]===========================
        public GeometryButton ()
        {
            this.CustomShapeOutlineThickness = 0.0;
        }

        /// <summary>
        /// Used by the runtime when AppKit needs a managed peer for a native button whose peer is gone (one disposed while
        /// still in a window, say). It only answers AppKit's calls. None of its managed state survives a dispose, so a
        /// call that needs that state can still fail: dispose it only once AppKit is done with it.
        /// </summary>
        protected GeometryButton (NativeHandle handle) : base(handle)
        {
            this.CustomShapeOutlineThickness = 0.0;
        }

        // ===========[ Properties ]============================================
        /// <summary>
        /// The shape, as path markup (for example "M0,0 L10,5 L0,10 Z"). Setting markup that does not parse clears the
        /// shape and logs the parse error. AJutButton's CustomShape takes the parsed shape.
        /// </summary>
        public string GeometryMarkup
        {
            get => m_geometryMarkup;
            set
            {
                m_geometryMarkup = value;
                if (String.IsNullOrWhiteSpace(value))
                {
                    this.CustomShape = null;
                }
                else if (PathMarkup.TryParse(value, out PathMarkupData data, out string error))
                {
                    this.CustomShape = data;
                }
                else
                {
                    Logger.LogError($"[GeometryButton] {error}");
                    this.CustomShape = null;
                }
            }
        }

        /// <summary>The shape as parsed path data, which is AJutButton's CustomShape</summary>
        public PathMarkupData Geometry
        {
            get => this.CustomShape;
            set => this.CustomShape = value;
        }

        /// <summary>How the shape is fitted to the button, UniformToFill by default, which is AJutButton's CustomShapeStretch</summary>
        public ePathStretch GeometryStretch
        {
            get => this.CustomShapeStretch;
            set => this.CustomShapeStretch = value;
        }

        /// <summary>Width of the outline traced around the shape in points; 0, the default, draws no outline. AJutButton's CustomShapeOutlineThickness.</summary>
        public double TraceThickness
        {
            get => this.CustomShapeOutlineThickness ?? 0.0;
            set => this.CustomShapeOutlineThickness = value;
        }

        /// <summary>
        /// With nothing constraining it, the button is the size of its shape (plus its outline), and at least big enough
        /// for its title, as it has always measured; with neither, it has no size of its own
        /// </summary>
        public override CGSize IntrinsicContentSize
        {
            get
            {
                PathMarkupData shape = this.CustomShape;
                bool hasShape = (shape != null) && !shape.Bounds.IsEmpty;
                if (!hasShape && (this.Title.Length == 0))
                {
                    return new CGSize(NSView.NoIntrinsicMetric, NSView.NoIntrinsicMetric);
                }

                double trace = this.TraceThickness;
                double width = hasShape ? shape.Bounds.Width + trace : 0.0;
                double height = hasShape ? shape.Bounds.Height + trace : 0.0;
                if (this.Title.Length > 0)
                {
                    CGSize titleSize = new NSAttributedString(this.Title, new NSStringAttributes { Font = this.TitleFont }).Size;
                    width = Math.Max(width, Math.Ceiling((double)titleSize.Width));
                    height = Math.Max(height, Math.Ceiling((double)titleSize.Height));
                }

                return new CGSize((nfloat)width, (nfloat)height);
            }
        }

        internal override bool HitsShapeOnly => false;

        // Shipped, a GeometryButton with no shape drew only its title
        internal override bool IsShapeOnly => true;
    }
}
