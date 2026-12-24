namespace AJut.IO
{
    using AJut.Text;
    using System.IO;

    public class FileTextTracker : TrackedStringManager
    {
        public string Path { get; private set; }

        public FileTextTracker(string filePath) : base(File.ReadAllText(filePath))
        {
            this.Path = filePath;
        }

        /// <summary>
        /// Write back to the file this tracker represents (if any changes are present)
        /// </summary>
        public void WriteBack(OpenForWriteFunction fileOpener = null)
        {
            if (this.HasChanges)
            {
                fileOpener = fileOpener ?? File.OpenWrite;
                using (FileStream stream = fileOpener(this.Path))
                {
                    if (stream != null)
                    {
                        using StreamWriter writer = new StreamWriter(stream);
                        writer.Write(this.Text);
                        writer.Flush();

                        // File.OpenWrite, and most any opener a caller passes in, leaves the old text in place, so the end of
                        //  a longer old text would be left after the new
                        stream.SetLength(stream.Position);
                    }
                }
            }
        }
    }
}
