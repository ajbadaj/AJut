namespace AJut.UX.Controls
{
    using System;
    using AJut.UX.Helpers;
    using ObjCRuntime;
    using UIKit;

    /// <summary>
    /// The shipped shape button, kept so existing code builds and looks the same: an AJutButton whose shape is
    /// <see cref="AJutButton.CustomShape"/>. Its members map onto AJutButton's (BackgroundGeometry onto CustomShape,
    /// GeometryStretch onto CustomShapeStretch, TraceThickness onto CustomShapeOutlineThickness), it traces no outline until
    /// given a TraceThickness, as it always has, and its whole box takes touches, as it always has, where an AJutButton
    /// with a custom shape takes them only inside a shape big enough for a finger.
    /// </summary>
    [Obsolete("GeometryButton is now AJutButton with its CustomShape set. GeometryButton is removed at the next major version.")]
    public class GeometryButton : AJutButton
    {
        // ===========[ Setup/Construction/Teardown ]===================================
        public GeometryButton ()
        {
            this.Setup();
        }

        /// <summary>Used by the runtime when UIKit creates the managed peer for an existing native button.</summary>
        protected GeometryButton (NativeHandle handle) : base(handle)
        {
            this.Setup();
        }

        // The shipped button's face: no outline until given one, always clipped to itself (UniformToFill overflows), and the
        //  plain configuration's own content insets, not the bordered button padding AJutButton takes
        private void Setup ()
        {
            this.CustomShapeOutlineThickness = 0;
            this.ClipsToBounds = true;

            UIButtonConfiguration configuration = this.Configuration ?? UIButtonConfiguration.PlainButtonConfiguration;
            configuration.ContentInsets = UIButtonConfiguration.PlainButtonConfiguration.ContentInsets;
            this.Configuration = configuration;
        }

        // ===========[ Properties ]===================================
        /// <summary>The shape drawn behind the content, from <see cref="PathMarkup.Parse"/>. Null draws nothing. AJutButton's CustomShape.</summary>
        public PathMarkupData BackgroundGeometry
        {
            get => this.CustomShape;
            set => this.CustomShape = value;
        }

        /// <summary>How the shape is fitted to the button. Defaults to UniformToFill, as WinUI3's does. AJutButton's CustomShapeStretch.</summary>
        public ePathStretch GeometryStretch
        {
            get => this.CustomShapeStretch;
            set => this.CustomShapeStretch = value;
        }

        /// <summary>The width of the line traced around the shape. Zero (the default) traces nothing. AJutButton's CustomShapeOutlineThickness.</summary>
        public nfloat TraceThickness
        {
            get => this.CustomShapeOutlineThickness ?? 0;
            set => this.CustomShapeOutlineThickness = value;
        }

        internal override bool HitsShapeOnly => false;

        // Shipped, a GeometryButton painted no box with no shape, and was sized by its content alone
        internal override bool IsShapeOnly => true;
    }
}
