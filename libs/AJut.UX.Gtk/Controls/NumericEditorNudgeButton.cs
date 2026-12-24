namespace AJut.UX.Controls
{
    using System;
    using System.Collections.Generic;
    using AJut.UX.Helpers;
    using AJut.UX.Theming;

    // ===========[ NumericEditorNudgeButton ]===================================
    // One of a NumericEditor's step buttons, half of the column beside its number: clear at rest, the bright highlight under the
    // mouse, and WinUI3's dark sheen while pressed, all at the 0.7 opacity WinUI3 sets on its own. The sheens are WinUI3's literal
    // gradients, the same over any theme as they are there. It steps on the press and repeats while held.
    //
    // It never takes the keyboard focus: a press on it while the number is being edited is part of that edit, and the arrow keys
    // do what it does.
    [GObject.Subclass<ManagedButton>]
    internal partial class NumericEditorNudgeButton : ManagedButton
    {
        private static readonly AJutGradientStop[] kIncreasePressedSheen = new[]
        {
            new AJutGradientStop(0.00, new ColorArgb(0xBB, 0x88, 0x88, 0x88)),
            new AJutGradientStop(0.05, new ColorArgb(0xCC, 0x33, 0x33, 0x33)),
            new AJutGradientStop(0.30, new ColorArgb(0xEE, 0x22, 0x22, 0x22)),
            new AJutGradientStop(0.65, new ColorArgb(0xBB, 0x66, 0x66, 0x66)),
            new AJutGradientStop(1.00, new ColorArgb(0xAA, 0x11, 0x11, 0x11)),
        };

        private static readonly AJutGradientStop[] kDecreasePressedSheen = new[]
        {
            new AJutGradientStop(0.00, new ColorArgb(0xAA, 0x11, 0x11, 0x11)),
            new AJutGradientStop(0.35, new ColorArgb(0xCC, 0x00, 0x00, 0x00)),
            new AJutGradientStop(0.75, new ColorArgb(0xCC, 0x88, 0x88, 0x88)),
            new AJutGradientStop(1.00, new ColorArgb(0xEE, 0x11, 0x11, 0x11)),
        };

        private bool m_isPositive;

        public static NumericEditorNudgeButton New (bool isPositive)
        {
            NumericEditorNudgeButton button = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            button.m_isPositive = isPositive;
            button.SetTooltipText(isPositive ? "Increase" : "Decrease");
            return button;
        }

        partial void Initialize ()
        {
            this.IsRepeating = true;
            this.SetFocusable(false);
        }

        protected override void OnSnapshot (Gtk.Snapshot snapshot)
        {
            const double kOpacity = 0.7;

            eManagedButtonState state = this.CurrentState;
            snapshot.PushOpacity(kOpacity);
            if (state == eManagedButtonState.Pressed)
            {
                IReadOnlyList<AJutGradientStop> sheen = m_isPositive ? kIncreasePressedSheen : kDecreasePressedSheen;
                snapshot.AppendRoundedGradient(this.GetWidth(), this.GetHeight(), 0.0, sheen);
            }
            else if (state == eManagedButtonState.PointerOver)
            {
                string key = m_isPositive ? AJutThemeKeys.NumericEditor_IncreasePointerOverBackground : AJutThemeKeys.NumericEditor_DecreasePointerOverBackground;
                snapshot.AppendThemedBox(key, 0.0, 0.0, this.GetWidth(), this.GetHeight());
            }

            snapshot.Pop();
        }
    }
}
