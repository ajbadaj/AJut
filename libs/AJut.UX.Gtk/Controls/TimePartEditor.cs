namespace AJut.UX.Controls
{
    using System;

    // ===========[ TimePartEditor ]=============================================
    // The hour or the minute of a TimeOfDayEditor: a NumericEditor in its looks, its keys, and its step buttons, and not in
    // what it makes of them. An hour is no plain number. A step past 12 goes on to 1, 15 is 3 in the afternoon, and a half
    // typed hour is no hour yet, where a NumericEditor stops at its bounds and takes each keystroke as it comes. So what is
    // typed stays as it is until it is entered, by Return or by leaving the box, and that and each step are handed on.
    //
    // It shows the text it is given, and Value is never set.
    [GObject.Subclass<NumericEditor>]
    internal partial class TimePartEditor : NumericEditor
    {
        // ===========[ Setup/Construction/Teardown ]===========================
        /// <summary>Makes a box for a part of a time, which a screen reader calls <paramref name="name"/></summary>
        public static TimePartEditor New (string name, int bigStep)
        {
            TimePartEditor editor = NewWithProperties(Array.Empty<GObject.ConstructArgument>());
            editor.TextField.SetAccessibleName(name);
            editor.BigNudge = bigStep;
            return editor;
        }

        partial void Initialize ()
        {
            const int kDigits = 2;
            const float kCentered = 0.5f;

            this.TextField.SetWidthChars(kDigits);
            this.TextField.SetMaxWidthChars(kDigits);
            this.TextAlignment = kCentered;

            // There is nothing smaller than one hour or one minute to step by
            this.SmallNudge = this.Nudge;
        }

        // ===========[ Events ]================================================
        /// <summary>Raised when the text is entered, by Return or by leaving the box, changed or not</summary>
        public event EventHandler<EventArgs> TextEntered;

        /// <summary>Raised for each step asked for, with how many it is, down being negative</summary>
        public event EventHandler<EventArgs<int>> Stepped;

        // ===========[ Properties ]============================================
        /// <summary>What the box shows, which while it is typed in can be anything</summary>
        public string Text
        {
            get => this.TextField.GetText();
            set => ((INumericEditorHost)this).ShowText(value);
        }

        // ===========[ Helper Methods ]========================================
        private protected override void TakeEditedText (string text) { }
        private protected override void CommitText () => this.TextEntered?.Invoke(this, EventArgs.Empty);
        private protected override void NudgeBy (bool isPositive, double amount) => this.Stepped?.Invoke(this, new EventArgs<int>(isPositive ? (int)amount : -(int)amount));
    }
}
