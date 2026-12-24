namespace AJutShowRoomGtk.UI
{
    using System;
    using AJut.UX.Controls;

    // The code beside each example, in a monospace block with a copy button. The GTK twin of the WinUI3 showroom's
    // ShowroomCodeDisplay.
    public sealed class ShowroomCodeDisplay
    {
        private const int kRoomAround = 10;

        private readonly string m_code;
        private readonly AJutButton m_copyButton = AJutButton.New();

        // ===========[ Setup/Construction/Teardown ]===========================
        public ShowroomCodeDisplay (string code)
        {
            m_code = code ?? String.Empty;

            m_copyButton.Title = "Copy";
            m_copyButton.SetHalign(Gtk.Align.End);
            m_copyButton.Clicked += this.CopyButton_Clicked;

            Gtk.Label codeText = ShowroomStyle.Body(m_code);
            codeText.AddCssClass("monospace");
            codeText.SetSelectable(true);

            Gtk.Box column = Gtk.Box.New(Gtk.Orientation.Vertical, 6).WithMargin(kRoomAround);
            column.Append(m_copyButton);
            column.Append(codeText);
            this.View = ShowroomStyle.Card(ShowroomStyle.CodeBackground, column);
        }

        public void Teardown () => m_copyButton.Clicked -= this.CopyButton_Clicked;

        // ===========[ Events ]================================================
        private void CopyButton_Clicked (object sender, EventArgs e) => m_copyButton.GetClipboard().SetText(m_code);

        // ===========[ Properties ]============================================
        public Gtk.Widget View { get; }
    }
}
