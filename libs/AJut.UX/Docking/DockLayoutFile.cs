namespace AJut.UX.Docking
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using AJut.IO;
    using AJut.Text.AJson;

    // ===========[ DockLayoutFile ]=============================================
    // A docking layout file: the root window's zones by group id ("Core"), then each tearoff
    // window's place, size, maximized or full screen state, and zones ("Ancillary"). The zone
    // trees are DockZoneSerializationData. Positions and sizes are in the units the toolkit places
    // windows by; WinUI3 wrote this shape first, in physical pixels from the top left.
    internal static class DockLayoutFile
    {
        // ===========[ Public Interface Methods ]==============================
        /// <summary>Writes <paramref name="contents"/> to <paramref name="filePath"/>, creating its folder; false (and logged) on any failure</summary>
        public static bool Write (string? filePath, Contents contents) => WriteJson(filePath, JsonHelper.BuildJsonForObject(contents));

        /// <summary>
        /// Writes a layout's json to <paramref name="filePath"/>, creating its folder; false (and logged) on any failure, with
        /// the layout already there left as it was. The layout it replaces is kept beside it, as the same file name with .bak
        /// added.
        /// </summary>
        public static bool WriteJson (string? filePath, Json json)
        {
            const string kBackupExtension = ".bak";
            const string kUnfinishedExtension = ".tmp";

            if (json.HasErrors)
            {
                Logger.LogError(json.GetErrorReport());
                return false;
            }

            try
            {
                string fullPath = Path.GetFullPath(filePath!);
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                string text = json.ToString();

                // 1. A layout that hasn't changed isn't written again. An app that saves as it closes can save the same one run
                //    after run, and backing that up would lose the last one that was any different.
                bool replacesALayout = File.Exists(fullPath);
                if (replacesALayout && File.ReadAllText(fullPath) == text)
                {
                    return true;
                }

                // 2. Written in full to a file of its own first, so a write that is cut short (the disk fills, or the app is
                //    killed) never leaves half a layout where the whole one was
                string unfinishedPath = fullPath + kUnfinishedExtension;
                File.WriteAllText(unfinishedPath, text);

                // 3. Then swapped in. A backup that can't be made is no reason to lose the layout being saved.
                if (replacesALayout)
                {
                    try
                    {
                        File.Copy(fullPath, fullPath + kBackupExtension, overwrite: true);
                    }
                    catch (Exception ex)
                    {
                        Logger.LogError($"Docking serialization: could not back up the layout in '{fullPath}' before replacing it", ex);
                    }
                }

                File.Move(unfinishedPath, fullPath, overwrite: true);
                return true;
            }
            catch (Exception ex)
            {
                Logger.LogError($"Failed to write layout to '{filePath ?? "<null>"}'", ex);
                return false;
            }
        }

        /// <summary>Opens a layout file for reading, or gives null (and logs) when the path is not a valid local path</summary>
        public static Stream? OpenRead (string? filePath)
        {
            if (!Uri.TryCreate(filePath, UriKind.RelativeOrAbsolute, out Uri? uri))
            {
                Logger.LogError($"Docking: Invalid layout path '{filePath ?? "<null>"}'");
                return null;
            }

            return FileHelpers.GetStreamFromLocalFileUri(uri);
        }

        /// <summary>
        /// Parses a layout file's contents, or gives null (and logs why). Anything in it that parses but can't be built into
        /// its part of the layout is logged too, and that part is left empty.
        /// </summary>
        public static Contents? Read (Stream stream)
        {
            var json = JsonHelper.ParseFile(stream);
            if (json.HasErrors)
            {
                Logger.LogError("Dock Loading Error: Failed to parse layout JSON");
                Logger.LogError(json.GetErrorReport());
                return null;
            }

            // Built from the whole Json rather than its document, so what can't be built is reported on it instead of lost
            var contents = JsonHelper.BuildObjectForJson<Contents>(json);
            if (json.HasErrors)
            {
                Logger.LogError("Dock Loading Error: Part of the layout could not be read");
                Logger.LogError(json.GetErrorReport());
            }

            if (contents == null)
            {
                Logger.LogError("Dock Loading Error: Failed to deserialize SerializationInfo");
                return null;
            }

            return contents;
        }

        // ===========[ Subclasses/structs ]====================================
        /// <summary>A whole layout file</summary>
        [OptimizeAJson]
        public class Contents
        {
            public CoreLayout? Core { get; set; }
            public TearoffLayout[]? Ancillary { get; set; }
        }

        /// <summary>The root window's zone trees, by the group id each root zone was registered under</summary>
        [OptimizeAJson]
        public class CoreLayout
        {
            public Dictionary<string, DockZoneSerializationData> ZoneInfoByRoot { get; set; } = new Dictionary<string, DockZoneSerializationData>();
        }

        /// <summary>One tearoff window: its place, size and state, and its zone tree</summary>
        [OptimizeAJson]
        public class TearoffLayout
        {
            public int WindowX { get; set; }
            public int WindowY { get; set; }
            public int WindowWidth { get; set; }
            public int WindowHeight { get; set; }
            public bool IsMaximized { get; set; }
            public bool IsFullscreen { get; set; }
            public DockZoneSerializationData? State { get; set; }
        }
    }
}
