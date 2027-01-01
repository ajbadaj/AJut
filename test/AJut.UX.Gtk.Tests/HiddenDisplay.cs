namespace AJut.UX.Tests
{
    using System;
    using System.Diagnostics;

    /// <summary>
    /// An X display that draws to memory (Xvfb) rather than to a screen, so tests can open windows and move the mouse without
    /// touching the desktop of whoever is running them. It is gone once this is disposed, or once this process dies.
    /// </summary>
    internal sealed class HiddenDisplay : IDisposable
    {
        private readonly Process m_server;

        // ===========[ Setup/Construction/Teardown ]===================================
        /// <summary>Starts the display, and returns once it is up</summary>
        public HiddenDisplay ()
        {
            // xvfb-run (it comes with the xvfb package) picks a free display number, makes the display's access file, waits for the
            // display to be ready, runs a command, and takes the display down when that command ends. The command here prints where
            // the display is, and then reads standard input until it closes. Dispose closes it, and so does the system if this
            // process is killed, so a crashed run leaves no display behind.
            //
            // Starting Xvfb directly with -displayfd looks simpler, since Xvfb then picks the number itself. It does not work under
            // the Windows Subsystem for Linux, where the folder X keeps its sockets in (/tmp/.X11-unix) is read-only: Xvfb puts up
            // with that when it is given a number, as xvfb-run does, but not when it is asked to find one.
            const string kScreen = "-screen 0 1280x1024x24";
            const string kPrintDisplayAndHold = "echo \"$DISPLAY\"; echo \"$XAUTHORITY\"; exec cat";

            var startInfo = new ProcessStartInfo("xvfb-run")
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
            };
            foreach (string argument in new[] { "-a", "-s", kScreen, "sh", "-c", kPrintDisplayAndHold })
            {
                startInfo.ArgumentList.Add(argument);
            }

            m_server = Process.Start(startInfo);
            this.Name = m_server.StandardOutput.ReadLine();
            this.AuthorityFilePath = m_server.StandardOutput.ReadLine();
            if (String.IsNullOrEmpty(this.Name))
            {
                m_server.WaitForExit();
                throw new InvalidOperationException($"xvfb-run could not start a hidden display, and exited with code {m_server.ExitCode}");
            }
        }

        public void Dispose ()
        {
            m_server.StandardInput.Close();
            m_server.WaitForExit();
            m_server.Dispose();
        }

        // ===========[ Public Interface Methods ]===================================
        /// <summary>Runs one xdotool command on the tests' display, and returns once it has been sent</summary>
        public static void RunXDoTool (params string[] arguments)
        {
            var startInfo = new ProcessStartInfo("xdotool", arguments)
            {
                UseShellExecute = false,
                RedirectStandardError = true,
            };

            // Always the hidden display by name: this process's own DISPLAY can be the desktop of whoever is running the tests
            startInfo.Environment["DISPLAY"] = GtkTestThread.Display.Name;
            startInfo.Environment["XAUTHORITY"] = GtkTestThread.Display.AuthorityFilePath;

            using (Process process = Process.Start(startInfo))
            {
                string errors = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException($"xdotool exited with code {process.ExitCode}: {errors}");
                }
            }
        }

        // ===========[ Properties ]===================================
        /// <summary>The display's name, as the DISPLAY environment variable takes it (":99")</summary>
        public string Name { get; }

        /// <summary>The file that lets a program onto the display, as the XAUTHORITY environment variable takes it</summary>
        public string AuthorityFilePath { get; }
    }
}
