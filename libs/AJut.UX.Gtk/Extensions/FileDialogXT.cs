namespace AJut.UX
{
    using System;
    using System.Runtime.InteropServices;
    using AJut;
    using AJut.IO;

    /// <summary>
    /// Asking for a file or a folder with the desktop's own file dialog. GirCore 0.8.1 has calls for these, but they can't be canceled, so
    /// a control taken out of its window would leave its dialog behind. They also throw when the dialog is closed with nothing chosen,
    /// which is an ordinary thing to do. These are made the way GirCore's are, on what it keeps in its Internal namespaces.
    /// </summary>
    internal static class FileDialogXT
    {
        private delegate void DialogStart (IntPtr dialog, IntPtr parent, IntPtr cancellable, Gio.Internal.AsyncReadyCallback callback, IntPtr userData);
        private delegate IntPtr DialogFinish (IntPtr dialog, IntPtr result, out GLib.Internal.ErrorOwnedHandle error);

        // ===========[ Public Interface Methods ]===================================
        /// <summary>
        /// Opens the dialog over <paramref name="parent"/> to pick a file that is there, and returns at once. <paramref name="onClosed"/>
        /// is called on the GTK thread once it has closed, always, with the path or with null when none was chosen.
        /// </summary>
        /// <param name="dialog">The dialog, with whatever title, filters, and starting place it is to have</param>
        /// <param name="parent">The window it belongs to</param>
        /// <param name="cancellable">Cancel this to close the dialog from code</param>
        /// <param name="onClosed">Gets the path chosen, or null</param>
        public static void ChooseFileToOpen (this Gtk.FileDialog dialog, Gtk.Window parent, Gio.Cancellable cancellable, Action<string> onClosed)
        {
            dialog.Choose(parent, cancellable, Gtk.Internal.FileDialog.Open, Gtk.Internal.FileDialog.OpenFinish, onClosed);
        }

        /// <summary>As <see cref="ChooseFileToOpen"/>, for a file to save to. The dialog itself asks before a file that is there is chosen.</summary>
        public static void ChooseFileToSave (this Gtk.FileDialog dialog, Gtk.Window parent, Gio.Cancellable cancellable, Action<string> onClosed)
        {
            dialog.Choose(parent, cancellable, Gtk.Internal.FileDialog.Save, Gtk.Internal.FileDialog.SaveFinish, onClosed);
        }

        /// <summary>As <see cref="ChooseFileToOpen"/>, for a folder</summary>
        public static void ChooseFolder (this Gtk.FileDialog dialog, Gtk.Window parent, Gio.Cancellable cancellable, Action<string> onClosed)
        {
            dialog.Choose(parent, cancellable, Gtk.Internal.FileDialog.SelectFolder, Gtk.Internal.FileDialog.SelectFolderFinish, onClosed);
        }

        /// <summary>
        /// Offers the groups of an AJut file filter (Description|*.ext;*.ext2|Description|*.ext3), each by its description, the first one
        /// picked. A filter that is only patterns is one group. One that takes any file offers nothing to pick from.
        /// </summary>
        public static void OfferFilter (this Gtk.FileDialog dialog, string fileFilter)
        {
            const string kAnyFile = "*";
            if (String.IsNullOrEmpty(fileFilter))
            {
                return;
            }

            string[] parts = fileFilter.Split('|');
            bool isOnlyPatterns = parts.Length == 1;
            Gio.ListStore groups = Gio.ListStore.New(Gtk.FileFilter.GetGType());
            bool isAnyFileAll = true;
            for (int index = isOnlyPatterns ? 0 : 1; index < parts.Length; index += 2)
            {
                string[] extensions = PathHelpers.ParseExtensionsFrom(parts[index]);
                if (extensions.Length == 0)
                {
                    continue;
                }

                Gtk.FileFilter group = Gtk.FileFilter.New();
                group.SetName(parts[isOnlyPatterns ? 0 : index - 1].Trim());
                foreach (string extension in extensions)
                {
                    if (extension == kAnyFile)
                    {
                        group.AddPattern(kAnyFile);
                        continue;
                    }

                    // In any case, as a typed path is judged. An extension can also be a whole file name (*ajut.core.dll).
                    isAnyFileAll = false;
                    group.AddSuffix(extension);
                    group.AddPattern(extension);
                }

                groups.Append(group);
            }

            if (!isAnyFileAll)
            {
                dialog.SetFilters(groups);
            }
        }

        // ===========[ Helper Methods ]===================================
        private static void Choose (this Gtk.FileDialog dialog, Gtk.Window parent, Gio.Cancellable cancellable, DialogStart start, DialogFinish finish, Action<string> onClosed)
        {
            // Keeps itself, and with it the callback, until GTK has called it, which it does exactly once
            var handler = new Gio.Internal.AsyncReadyCallbackAsyncHandler(_OnDone);
            start(
                dialog.Handle.DangerousGetHandle(),
                parent.Handle.DangerousGetHandle(),
                cancellable.Handle.DangerousGetHandle(),
                handler.NativeCallback,
                IntPtr.Zero
            );

            void _OnDone (GObject.Object source, Gio.AsyncResult result, IntPtr data)
            {
                // The result holds the dialog's window, hidden, so it is let go here rather than whenever it is collected
                using var answer = (GObject.Object)result;
                IntPtr chosen = finish(
                    source.Handle.DangerousGetHandle(),
                    answer.Handle.DangerousGetHandle(),
                    out GLib.Internal.ErrorOwnedHandle error
                );
                using (error)
                {
                    if (!error.IsInvalid)
                    {
                        // Closed with nothing chosen, by the user or from code, is an error to GTK. Only the rest are.
                        if (error.GetCode() is not ((int)Gtk.DialogError.Dismissed or (int)Gtk.DialogError.Cancelled))
                        {
                            Logger.LogError($"[FileDialogXT] The file dialog failed: {Marshal.PtrToStringUTF8(error.GetMessage())}");
                        }

                        onClosed(null);
                        return;
                    }
                }

                // Something with no path of its own (a phone, a network place that isn't mounted) comes back as no path
                using var file = (Gio.FileHelper)GObject.Internal.InstanceWrapper.WrapHandle<Gio.FileHelper>(chosen, true);
                onClosed(file.GetPath());
            }
        }
    }
}
