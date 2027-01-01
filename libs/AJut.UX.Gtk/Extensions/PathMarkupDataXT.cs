namespace AJut.UX
{
    using AJut.UX.Helpers;

    /// <summary>Drawing AJut.UX path data with GTK</summary>
    public static class PathMarkupDataXT
    {
        /// <summary>
        /// Builds a Gsk.Path from path data, with every point run through <paramref name="fit"/> (identity when not given).
        /// Path data and GTK are both y-down, so it draws the right way up as it is. A Gsk.Path carries no fill rule: fill it,
        /// and test points against it, with <see cref="ToGskFillRule"/>.
        /// </summary>
        public static Gsk.Path ToGskPath (this PathMarkupData data, PathFit? fit = null)
        {
            PathFit transform = fit ?? PathFit.Identity;
            using (Gsk.PathBuilder builder = Gsk.PathBuilder.New())
            {
                foreach (PathCommand command in data.Commands)
                {
                    PathPoint end = transform.Apply(command.End);
                    switch (command.Kind)
                    {
                        case ePathCommand.MoveTo:
                            builder.MoveTo((float)end.X, (float)end.Y);
                            break;

                        case ePathCommand.LineTo:
                            builder.LineTo((float)end.X, (float)end.Y);
                            break;

                        case ePathCommand.CubicTo:
                            PathPoint control1 = transform.Apply(command.Control1);
                            PathPoint control2 = transform.Apply(command.Control2);
                            builder.CubicTo((float)control1.X, (float)control1.Y, (float)control2.X, (float)control2.Y, (float)end.X, (float)end.Y);
                            break;

                        case ePathCommand.Close:
                            builder.Close();
                            break;
                    }
                }

                return builder.ToPath();
            }
        }

        /// <summary>The fill rule path data is meant to be filled with, as GTK has it</summary>
        public static Gsk.FillRule ToGskFillRule (this PathMarkupData data)
        {
            return data.FillRule == ePathFillRule.Nonzero ? Gsk.FillRule.Winding : Gsk.FillRule.EvenOdd;
        }
    }
}
