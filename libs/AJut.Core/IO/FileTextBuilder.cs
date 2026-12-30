namespace AJut.IO
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Text;

    public class FileTextBuilder
    {
        public string Newline { get; set; }
        public string Tabbing { get; set; }

        StringBuilder m_builder = new StringBuilder();

        ushort m_currentTabOffset;

        public FileTextBuilder(string newline = "\r\n", string tabbing = "\t")
        {
            this.Newline = newline;
            this.Tabbing = tabbing;
        }

        public void Write(string format, params object[] formatArgs)
        {
            m_builder.AppendFormat(format, formatArgs);
        }

        public void WriteNewline(bool addTabbing = true)
        {
            this.Write(this.Newline);
            if(addTabbing)
            {
                this.WriteTabbing();
            }
        }

        public void WriteTabbing()
        {
            for (int numTabsRemaining = m_currentTabOffset; numTabsRemaining > 0; --numTabsRemaining)
            {
                this.Write(this.Tabbing);
            }
        }

        public void IncreaseTabbing()
        {
            ++m_currentTabOffset;
        }

        public void DecreaseTabbing()
        {
            if (m_currentTabOffset != 0)
            {
                --m_currentTabOffset;
            }
        }

        // Thought I'd obfuscate this incase I ever move away from StringBuilder,
        //  and because I wanted something more explicit.

        /// <summary>
        /// Compiles all the output text for the file.
        /// </summary>
        /// <returns>The compiled output text</returns>
        public string CompileText()
        {
            return m_builder.ToString();
        }

        /// <summary>
        /// Writes the output text to a stream, where the stream currently is.
        /// </summary>
        /// <param name="stream">The stream to write to</param>
        /// <param name="offset">How many bytes of the encoded text to skip, everything after them is written</param>
        /// <param name="encoding">The encoding to write the text in, UTF-8 when null</param>
        /// <returns><c>true</c> if the text was written, <c>false</c> (with the exception logged) if it wasn't</returns>
        public bool OutputTo(Stream stream, int offset = 0, Encoding encoding = null)
        {
            try
            {
                encoding ??= Encoding.UTF8;
                var outputBytes = encoding.GetBytes(this.CompileText());
                stream.Write(outputBytes, offset, outputBytes.Length - offset);
                return true;
            }
            catch(Exception exc)
            {
                Logger.LogError(exc);
                return false;
            }
        }

        /// <summary>
        /// Writes the output text to a file as its whole contents, making the file (and its directory) if there isn't one.
        /// </summary>
        /// <param name="filePath">The file to write to</param>
        /// <param name="forceWritable">Clear the file's readonly flag first, rather than fail on it</param>
        /// <returns><c>true</c> if the file now holds the output text, <c>false</c> if it could not be opened or written</returns>
        public bool OutputToFile(string filePath, bool forceWritable = false)
        {
            if (!FileHelpers.TryOpenForWrite(filePath, forceWritable, out FileStream stream))
            {
                return false;
            }

            using (stream)
            {
                if (!this.OutputTo(stream))
                {
                    return false;
                }

                // The file was opened with its old text in place, so cut off whatever of it is past the new text
                stream.SetLength(stream.Position);
                return true;
            }
        }

        public override string ToString()
        {
            return CompileText();
        }
    }
}
