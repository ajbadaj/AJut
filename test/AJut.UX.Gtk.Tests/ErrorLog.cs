namespace AJut.UX.Tests
{
    using System;
    using System.IO;
    using AJut;
    using Microsoft.VisualStudio.TestTools.UnitTesting;

    /// <summary>
    /// What AJut's logger is told during one test. A widget that throws while GTK is drawing it, or a color key nobody
    /// registered, is logged and otherwise passes unseen, so a test of a control ends by checking there was nothing.
    /// </summary>
    internal sealed class ErrorLog
    {
        private static readonly object g_startLock = new object();
        private static bool g_isStarted;

        private readonly int m_startedAt;

        // ===========[ Setup/Construction/Teardown ]===================================
        public ErrorLog ()
        {
            lock (g_startLock)
            {
                if (!g_isStarted)
                {
                    Logger.CreateAndStartWritingToLogFileIn(Directory.CreateTempSubdirectory("ajut-gtk-tests-").FullName);
                    g_isStarted = true;
                }
            }

            m_startedAt = ReadAll().Length;
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Everything logged since this was made</summary>
        public string Read () => ReadAll().Substring(m_startedAt);

        /// <summary>Fails the test if AJut's widgets or colors reported a problem</summary>
        public void AssertIsClean ()
        {
            string logged = this.Read();
            foreach (string source in new[] { "[CustomWidget]", "[ThemedColors]", "[StockWidgetTheme]", "[AppStylesheet]", "[ThemedView]" })
            {
                Assert.IsFalse(logged.Contains(source, StringComparison.Ordinal), "The controls logged a problem: " + logged);
            }
        }

        // ===========[ Helper Methods ]===================================
        private static string ReadAll ()
        {
            Logger.ForceFlushToFile();
            return Logger.ReadCurrentLogFromDisk() ?? String.Empty;
        }
    }
}
