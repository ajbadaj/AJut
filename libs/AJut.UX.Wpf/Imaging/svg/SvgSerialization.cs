namespace AJut.UX
{
    using System;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using System.Windows;
    using System.Windows.Media;
    using System.Windows.Shapes;
    using System.Xml;
    using AJut.Storage;
    using AJut.Tree;
    using AJut.UX.Helpers;
    using File = System.IO.File;
    using Stream = System.IO.Stream;

    /// <summary>
    /// Utilities for serialization to and from the scalable vector graphics (svg) format
    /// </summary>
    public static class SvgSerialization
    {
        private const string kSvgNamespace = "http://www.w3.org/2000/svg";
        private const string kXamlNonzeroPrefix = "F1";

        // ==================== [ Main Interface ] ========================

        /// <summary>
        /// Load an <see cref="SvgSource"/> from the given file path
        /// </summary>
        public static SvgSource LoadSvg (string filePath)
        {
            using (Stream file = File.OpenRead(filePath))
            {
                return LoadSvg(file);
            }
        }

        /// <summary>
        /// Load an <see cref="SvgSource"/> from the given stream
        /// </summary>
        public static SvgSource LoadSvg (Stream stream)
        {
            // Lengths in mm and cm are read at 96 to the inch, never at the display's dpi: a WPF unit is 1/96 of an inch on
            //  every display, and WPF scales it to the display's dpi itself, so reading at that dpi would scale it twice
            SvgDocument document = SvgParsing.Parse(stream);
            return document == null ? null : new SvgSource(ToTreeElement(document.Root), document.Metadata);
        }

        /// <summary>
        /// Load an <see cref="SvgSource"/> from the given stream. The same as <see cref="LoadSvg(Stream)"/>: <paramref name="hwnd"/>
        /// is not needed, since lengths in mm and cm come to the same number of WPF units on every display.
        /// </summary>
        public static SvgSource LoadSvg (Stream stream, IntPtr hwnd)
        {
            return LoadSvg(stream);
        }

        /// <summary>
        /// Convert an existing <see cref="Path"/> to an <see cref="SvgSource"/>
        /// </summary>
        public static SvgSource ConvertPathToSvg (Path path)
        {
            string id = path.Name ?? Guid.NewGuid().ToString();
            return new SvgSource(new SvgTreeElement($"{id}__root", path.Data, path.Fill, path.StrokeThickness, path.Stroke), new SvgMetadata(id, path.ActualWidth, path.ActualHeight));
        }

        /// <summary>
        /// Write an <see cref="SvgSource"/> to the given file path, making the file or replacing the one there. A save that fails
        /// leaves the file that was there as it was.
        /// </summary>
        /// <exception cref="InvalidOperationException">Nothing in <paramref name="source"/> has a path to write</exception>
        public static void WriteSvgTo (SvgSource source, string filePath)
        {
            // The drawing goes to a new file beside the old one, which takes the old one's place only once it is whole.
            //  Written over the old one, a save that failed part way would leave neither drawing.
            string target = System.IO.Path.GetFullPath(filePath);
            string replacement = $"{target}.{Guid.NewGuid():N}.tmp";
            bool isWhole = false;
            try
            {
                using (Stream file = File.Create(replacement))
                {
                    WriteSvgTo(source, file);
                }

                isWhole = true;
                if (File.Exists(target))
                {
                    // Unlike a move over it, this keeps the old file's attributes and permissions
                    File.Replace(replacement, target, destinationBackupFileName: null, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(replacement, target);
                }
            }
            finally
            {
                // Windows can fail a replace with the old file already gone (ReplaceFile's ERROR_UNABLE_TO_MOVE_REPLACEMENT),
                //  and then the new one is the only drawing left, so it stays
                if (File.Exists(replacement) && (!isWhole || File.Exists(target)))
                {
                    File.Delete(replacement);
                }
            }
        }

        /// <summary>
        /// Write an <see cref="SvgSource"/> to the given stream
        /// </summary>
        /// <exception cref="InvalidOperationException">Nothing in <paramref name="source"/> has a path to write, and nothing was written</exception>
        public static void WriteSvgTo (SvgSource source, Stream stream)
        {
            if (!TreeTraversal<SvgTreeElement>.All(source.Root).Any(e => e.Data != null))
            {
                throw new InvalidOperationException("There is nothing to write: no element of this svg has a path");
            }

            XmlDocument doc = new XmlDocument();
            doc.AppendChild(doc.CreateXmlDeclaration("1.0", Encoding.UTF8.EncodingName, "no"));
            var svg = doc.CreateNode(XmlNodeType.Element, "svg", kSvgNamespace);
            doc.AppendChild(svg);

            AddAttribute(svg, "id", source.Metadata.Id);

            // Every number is written culture-invariant: svg numbers use a period whatever culture the app runs in
            AddAttribute(svg, "width", IsSize(source.Metadata.Width) ? FormattableString.Invariant($"{source.Metadata.Width}px") : null);
            AddAttribute(svg, "height", IsSize(source.Metadata.Height) ? FormattableString.Invariant($"{source.Metadata.Height}px") : null);

            // The elements are already placed in the svg's own width and height, padding and all, so the viewBox is that size
            //  from 0,0. The bounds of what is drawn would stretch the drawing over its padding.
            if (TryGetDrawingSize(source.Metadata, out double drawingWidth, out double drawingHeight))
            {
                AddAttribute(svg, "viewBox", FormattableString.Invariant($"0 0 {drawingWidth} {drawingHeight}"));
            }

            AddAttribute(svg, "version", "1.1");

            // The svg element stands for a root that only groups. A root with a path of its own (ConvertPathToSvg makes one)
            //  is written inside it.
            if (source.Root.Data != null)
            {
                WriteElement(svg, source.Root, String.Empty);
            }
            else
            {
                source.Root.Children.ForEach(c => WriteElement(svg, c, TransformToJsString(source.Root.LocalTransform)));
            }

            XmlWriterSettings settings = new XmlWriterSettings
            {
                Indent = true,
                IndentChars = "  ",
                NewLineChars = "\r\n",
                NewLineHandling = NewLineHandling.Replace
            };
            using (XmlWriter writer = XmlWriter.Create(stream, settings))
            {
                doc.Save(writer);
            }
        }

        // ==================== [ Helper Utilities ] ========================

        // Writes an element and what is under it, depth first, which is the order it is drawn in. A path can't hold other
        //  elements in svg, so what is under one goes beside it, after it, and outerTransform brings along the transforms of
        //  parents that wrote no g to carry them.
        private static void WriteElement (XmlNode target, SvgTreeElement element, string outerTransform)
        {
            string transform = JoinTransforms(outerTransform, TransformToJsString(element.LocalTransform));
            if (element.Data == null)
            {
                XmlNode group = target.OwnerDocument.CreateNode(XmlNodeType.Element, "g", kSvgNamespace);
                AddAttribute(group, "id", element.Id);
                AddAttribute(group, "style", BuildStyle(element, null, element.StrokeWidth));
                AddAttribute(group, "transform", transform);
                target.AppendChild(group);
                element.Children.ForEach(c => WriteElement(group, c, String.Empty));
                return;
            }

            // A geometry of any kind as a path, since only a path's text is svg path data (a RectangleGeometry's is its
            //  type's name). The text is its own figures, and a read puts a path's transforms (its own, its groups' and the
            //  viewBox's) on the geometry, so they go with it or the path comes back moved.
            PathGeometry geometry = PathGeometry.CreateFromGeometry(element.Data);
            Matrix geometryMatrix = geometry.Transform?.Value ?? Matrix.Identity;
            string geometryTransform = geometryMatrix.IsIdentity ? String.Empty : TransformToJsString(geometry.Transform);

            // SVG scales a stroke along with its path. WPF does not scale one by its geometry's transform, so an element's
            //  width is as it is drawn, and is written as it is before that transform scales it: the square root of how much
            //  the transform scales an area, as SvgMatrix.AverageScale has it for a read.
            double scale = Math.Sqrt(Math.Abs(geometryMatrix.Determinant));
            double strokeWidth = scale > 0.0 ? element.StrokeWidth / scale : element.StrokeWidth;

            // XAML starts path data with F1 for a nonzero fill, which svg does not have: it says so with fill-rule, and only
            //  for evenodd, since nonzero is its default
            string pathData = ((IFormattable)geometry).ToString(null, CultureInfo.InvariantCulture);
            if (pathData.StartsWith(kXamlNonzeroPrefix, StringComparison.Ordinal))
            {
                pathData = pathData.Substring(kXamlNonzeroPrefix.Length);
            }

            XmlNode path = target.OwnerDocument.CreateNode(XmlNodeType.Element, "path", kSvgNamespace);
            AddAttribute(path, "transform", JoinTransforms(transform, geometryTransform));
            AddAttribute(path, "id", element.Id);
            AddAttribute(path, "style", BuildStyle(element, geometry, strokeWidth));
            AddAttribute(path, "d", pathData);
            target.AppendChild(path);
            element.Children.ForEach(c => WriteElement(target, c, transform));
        }

        // An element's paint, or null when it has none. geometry is null for a group.
        private static string BuildStyle (SvgTreeElement element, PathGeometry geometry, double strokeWidth)
        {
            StringBuilder style = new StringBuilder();
            if (BrushToJSString(element.FillBrush) is string fill)
            {
                style.Append($"fill:{fill};");
            }
            else if (geometry != null)
            {
                // SVG fills a path that names no fill black, so a path with none says so
                style.Append("fill:none;");
            }

            if (geometry?.FillRule == FillRule.EvenOdd)
            {
                style.Append("fill-rule:evenodd;");
            }

            string stroke = BrushToJSString(element.StrokeBrush);
            if (stroke != null)
            {
                style.Append($"stroke:{stroke};");
            }

            // SVG draws a stroke that names no width 1 wide, so a stroke of no width says so
            if ((strokeWidth > 0.0) || ((geometry != null) && (stroke != null)))
            {
                style.Append(FormattableString.Invariant($"stroke-width:{strokeWidth}px;"));
            }

            if (element.Opacity < 1.0)
            {
                style.Append(FormattableString.Invariant($"opacity:{element.Opacity:0.0000}"));
            }

            return style.Length > 0 ? style.ToString() : null;
        }

        // The size the elements were placed in when the svg was read: its width and height, with the viewBox it was read with
        //  standing in for either one it does not give, as in SvgParsing. False for an svg with neither, whose elements are
        //  placed in no size at all.
        private static bool TryGetDrawingSize (SvgMetadata metadata, out double width, out double height)
        {
            width = metadata.Width;
            height = metadata.Height;
            if (IsSize(width) && IsSize(height))
            {
                return true;
            }

            // The x and y of its corner, then its width and height
            if (!metadata.TryGetArbitraryData("viewBox", out string viewBox)
                || (viewBox.Split(new[] { ',', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries) is not { Length: 4 } box)
                || !Double.TryParse(box[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double boxWidth)
                || !Double.TryParse(box[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double boxHeight)
                || !IsSize(boxWidth)
                || !IsSize(boxHeight))
            {
                return false;
            }

            if (IsSize(width))
            {
                height = width * boxHeight / boxWidth;
            }
            else if (IsSize(height))
            {
                width = height * boxWidth / boxHeight;
            }
            else
            {
                width = boxWidth;
                height = boxHeight;
            }

            return true;
        }

        // An svg that gives no size has a NaN one, and a Path that was never laid out has a size of 0
        private static bool IsSize (double length) => Double.IsFinite(length) && (length > 0.0);

        // Two transform lists as one, or null when there is nothing in either
        private static string JoinTransforms (string outer, string inner)
        {
            string joined = $"{outer} {inner}".Trim();
            return joined.Length > 0 ? joined : null;
        }

        // A value there is none of (a path the document gave no id, a group with no paint) writes no attribute
        private static void AddAttribute (XmlNode target, string key, string value)
        {
            if (value == null)
            {
                return;
            }

            XmlAttribute attribute = target.OwnerDocument.CreateAttribute(key);
            attribute.Value = value;
            target.Attributes.Append(attribute);
        }

        private static string BrushToJSString (this Brush brush)
        {
            if (brush is SolidColorBrush solid)
            {
                return _ColorStr(solid.Color);
            }
            else if (brush is LinearGradientBrush lgb)
            {
                // CSS measures a gradient's angle clockwise from straight up, and y runs down
                StringBuilder sb = new StringBuilder();
                Vector dir = lgb.EndPoint - lgb.StartPoint;
                double angle = Math.Atan2(dir.X, -dir.Y) * 180.0 / Math.PI;

                _AppendWithGradientText(sb, "linear", FormattableString.Invariant($"{angle:0.00000}deg"), lgb.GradientStops);
                return sb.ToString();
            }
            else if (brush is RadialGradientBrush rgb)
            {
                StringBuilder sb = new StringBuilder();
                // Its numbers are fractions of the drawn bounds, which CSS writes as percents. A read puts the center in
                //  GradientOrigin (CoerceUtils), so that is the point written.
                Point center = rgb.GradientOrigin;
                string shape = FormattableString.Invariant($"ellipse {rgb.RadiusX * 100.0:0.####}% {rgb.RadiusY * 100.0:0.####}% at {center.X * 100.0:0.####}% {center.Y * 100.0:0.####}%");
                _AppendWithGradientText(sb, "radial", shape, rgb.GradientStops);
                return sb.ToString();
            }

            return null;

            // A stop's offset runs 0 to 1 and a gradient's text gives it as a percent
            void _AppendWithGradientText (StringBuilder _target, string _type, string _starter, GradientStopCollection _stops)
            {
                _target.Append($"{_type}-gradient(");
                _target.Append(_starter);
                foreach (GradientStop stop in _stops)
                {
                    _target.Append(FormattableString.Invariant($", {_ColorStr(stop.Color)} {stop.Offset * 100.0:0.####}%"));
                }
                _target.Append(")");
            }

            // An alpha short of opaque is written as rgba's 0 to 1, rounded up at the sixth place, so reading it back
            //  (which truncates to a byte) and any tool that rounds both come back to the same byte
            static string _ColorStr (Color _color)
            {
                if (_color.A == 255)
                {
                    return $"rgb({_color.R},{_color.G},{_color.B})";
                }

                double alpha = Math.Ceiling((_color.A / 255.0) * 1e6) / 1e6;
                return FormattableString.Invariant($"rgba({_color.R},{_color.G},{_color.B},{alpha:0.######})");
            }
        }

        private static string TransformToJsString (this Transform transform)
        {
            if (transform == Transform.Identity)
            {
                return "";
            }

            if (transform is TranslateTransform translate)
            {
                return FormattableString.Invariant($"translate({translate.X:0.00000000}, {translate.Y:0.00000000})");
            }
            else if (transform is ScaleTransform scale)
            {
                return FormattableString.Invariant($"scale({scale.ScaleX:0.00000000}, {scale.ScaleY:0.00000000})");
            }
            else if (transform is RotateTransform rot)
            {
                if ((rot.CenterX != 0.0) || (rot.CenterY != 0.0))
                {
                    return FormattableString.Invariant($"rotate({rot.Angle:0.00000000} {rot.CenterX:0.00000000} {rot.CenterY:0.00000000})");
                }

                return FormattableString.Invariant($"rotate({rot.Angle:0.00000000}deg)");
            }
            else if (transform is SkewTransform skew)
            {
                return FormattableString.Invariant($"skew({skew.AngleX:0.00000000}deg, {skew.AngleY:0.00000000}deg)");
            }
            else if (transform is MatrixTransform matrixTransform)
            {
                Matrix m = matrixTransform.Matrix;
                return FormattableString.Invariant($"matrix({m.M11:0.########} {m.M12:0.########} {m.M21:0.########} {m.M22:0.########} {m.OffsetX:0.########} {m.OffsetY:0.########})");
            }
            else if (transform is TransformGroup group)
            {
                // WPF's group applies its first child first and SVG's list applies its last entry first, so the children
                //  are written backwards, the mirror of how they are read
                return String.Join(" ", group.Children.Reverse().Select(TransformToJsString));
            }

            return "";
        }

        // The shared read, in WPF's types. WPF parses the path data itself, as it always has, and the transform goes
        //  on the geometry, never on the element, so the template, which also applies each element's FinalTransform,
        //  does not apply it twice. Null for a path WPF cannot read, which is left out as a path with no data is, so that one
        //  bad path does not cost the drawing the rest.
        private static SvgTreeElement ToTreeElement (SvgNode node)
        {
            if (!node.IsDrawn)
            {
                var group = new SvgTreeElement(node.Id, null);
                foreach (SvgNode child in node.Children)
                {
                    if (ToTreeElement(child) is SvgTreeElement element)
                    {
                        group.AddChild(element);
                    }
                }

                return group;
            }

            // The shared read has the document's fill-rule on its own path. Adding a geometry to another brings its figures and
            //  not its rule, so it is set here.
            PathGeometry geometry = new PathGeometry { FillRule = node.Path?.FillRule == ePathFillRule.EvenOdd ? FillRule.EvenOdd : FillRule.Nonzero };
            try
            {
                geometry.AddGeometry(Geometry.Parse(node.PathText));
            }
            catch (FormatException exc)
            {
                Logger.LogError($"[SVG] Left out a path that could not be read, with the id '{node.Id}'", exc);
                return null;
            }

            if (!node.Transform.IsIdentity)
            {
                SvgMatrix m = node.Transform;
                geometry.Transform = new MatrixTransform(new Matrix(m.M11, m.M12, m.M21, m.M22, m.OffsetX, m.OffsetY));
            }

            return new SvgTreeElement(node.Id, geometry, ToBrush(node.Fill), node.StrokeWidth, ToBrush(node.Stroke), node.Opacity);
        }

        private static Brush ToBrush (SvgPaint paint)
        {
            if (paint == null)
            {
                return null;
            }

            if (paint.Kind == eSvgPaintKind.Gradient)
            {
                return CoerceUtils.CoerceBrushFrom(paint.Text);
            }

            return new SolidColorBrush(Color.FromArgb(paint.Color.A, paint.Color.R, paint.Color.G, paint.Color.B));
        }
    }
}