namespace AJut.UX.Docking
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>Offering one drag as more than one type, which GirCore 0.8.1 has no binding for</summary>
    internal static class ContentProviderNative
    {
        /// <summary>One provider that offers what both do</summary>
        public static Gdk.ContentProvider Combine (Gdk.ContentProvider first, Gdk.ContentProvider second)
        {
            // GTK takes over the holds it is handed, and the two objects here keep their own
            IntPtr[] providers = { _Hold(first), _Hold(second) };
            return Gdk.ContentProvider.NewFromPointer(gdk_content_provider_new_union(providers, (UIntPtr)providers.Length), true);

            IntPtr _Hold (Gdk.ContentProvider provider) => g_object_ref(provider.Handle.DangerousGetHandle());
        }

        /// <summary>See https://docs.gtk.org/gdk4/ctor.ContentProvider.new_union.html</summary>
        [DllImport("libgtk-4.so.1")]
        private static extern IntPtr gdk_content_provider_new_union (IntPtr[] providers, UIntPtr count);

        [DllImport("libgobject-2.0.so.0")]
        private static extern IntPtr g_object_ref (IntPtr instance);
    }
}
