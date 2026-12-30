using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MmdPathUpdater.IO;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// "Choose a folder", using the same window Windows shows for opening a file
    /// (with the address bar, search box and favourites). What .NET Framework offers
    /// by itself is the old, small tree view; that one is used only if the modern
    /// one cannot be shown.
    /// </summary>
    internal static class FolderPicker
    {
        private const uint AllowMany = 0x200;
        private const uint PickFolders = 0x20;
        private const uint ForceFileSystem = 0x40;
        private const uint PathMustExist = 0x800;
        private const uint FileSystemPath = 0x80058000;
        private const int Cancelled = unchecked((int)0x800704C7);

        /// <summary>The chosen folder, or null when the user changed their mind.</summary>
        public static string Show(IWin32Window owner, string title, string startAt)
        {
            string[] chosen = ShowEither(owner, title, startAt, many: false);
            return chosen.Length == 0 ? null : chosen[0];
        }

        /// <summary>The chosen folders: one or, with Ctrl or Shift, several. None when the user changed their mind.</summary>
        public static string[] ShowMany(IWin32Window owner, string title) => ShowEither(owner, title, null, many: true);

        private static string[] ShowEither(IWin32Window owner, string title, string startAt, bool many)
        {
            try
            {
                return ShowModern(owner == null ? IntPtr.Zero : owner.Handle, title, startAt, many);
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is NotSupportedException
                                       || ex is EntryPointNotFoundException || ex is DllNotFoundException)
            {
                string folder = ShowClassic(owner, title, startAt);
                return folder == null ? new string[0] : new[] { folder };
            }
        }

        /// <summary>Gets the modern dialog ready without showing it. Used by Show, and by the tests.</summary>
        internal static object Prepare(string title, string startAt, bool many = false)
        {
            var dialog = (IFileOpenDialog)new FileOpenDialog();
            try
            {
                dialog.GetOptions(out uint options);
                dialog.SetOptions(options | PickFolders | ForceFileSystem | PathMustExist | (many ? AllowMany : 0));
                if (!string.IsNullOrEmpty(title)) dialog.SetTitle(title);

                IShellItem start = ItemFor(startAt);
                if (start != null)
                {
                    dialog.SetFolder(start);
                    Marshal.ReleaseComObject(start);
                }

                return dialog;
            }
            catch
            {
                Marshal.ReleaseComObject(dialog);
                throw;
            }
        }

        private static string[] ShowModern(IntPtr owner, string title, string startAt, bool many)
        {
            var dialog = (IFileOpenDialog)Prepare(title, startAt, many);
            try
            {
                int outcome = dialog.Show(owner);
                if (outcome == Cancelled) return new string[0];
                if (outcome != 0) Marshal.ThrowExceptionForHR(outcome);

                return Chosen(dialog);
            }
            finally
            {
                Marshal.ReleaseComObject(dialog);
            }
        }

        /// <summary>The folders chosen in a dialog that was closed with its button.</summary>
        internal static string[] Chosen(object shown)
        {
            ((IFileOpenDialog)shown).GetResults(out IShellItemArray chosen);
            try
            {
                chosen.GetCount(out uint count);
                var folders = new List<string>();
                for (uint i = 0; i < count; i++)
                {
                    chosen.GetItemAt(i, out IShellItem item);
                    try
                    {
                        item.GetDisplayName(FileSystemPath, out string path);
                        if (!string.IsNullOrEmpty(path)) folders.Add(path);
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(item);
                    }
                }

                return folders.ToArray();
            }
            finally
            {
                Marshal.ReleaseComObject(chosen);
            }
        }

        private static string ShowClassic(IWin32Window owner, string title, string startAt)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                dialog.Description = title ?? "";
                dialog.ShowNewFolderButton = false;
                if (new WindowsFileOps().FolderExists(startAt)) dialog.SelectedPath = startAt;
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.SelectedPath : null;
            }
        }

        private static IShellItem ItemFor(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return null;
            try
            {
                if (!new WindowsFileOps().FolderExists(folder)) return null; // also for one on a server
                Guid shellItem = typeof(IShellItem).GUID;
                int outcome = SHCreateItemFromParsingName(Path.GetFullPath(folder), IntPtr.Zero, ref shellItem, out IShellItem item);
                return outcome == 0 ? item : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException
                                       || ex is NotSupportedException || ex is System.Security.SecurityException)
            {
                return null; // the dialog then opens where Windows thinks best
            }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int SHCreateItemFromParsingName(string path, IntPtr bindContext, ref Guid interfaceId,
                                                              [MarshalAs(UnmanagedType.Interface)] out IShellItem item);

        [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7"), ClassInterface(ClassInterfaceType.None)]
        private class FileOpenDialog
        {
        }

        // The members must stay in exactly this order: it is the order Windows defines.
        [ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes(uint count, IntPtr filterSpec);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem folder);
            void SetFolder(IShellItem folder);
            void GetFolder(out IShellItem folder);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void GetResult(out IShellItem item);
            void AddPlace(IShellItem item, int place);
            void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string extension);
            void Close(int result);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr filter);
            void GetResults(out IShellItemArray items);
            void GetSelectedItems(out IShellItemArray items);
        }

        [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemArray
        {
            void BindToHandler(IntPtr bindContext, ref Guid handler, ref Guid interfaceId, out IntPtr result);
            void GetPropertyStore(int flags, ref Guid interfaceId, out IntPtr store);
            void GetPropertyDescriptionList(IntPtr keyType, ref Guid interfaceId, out IntPtr list);
            void GetAttributes(int flags, uint mask, out uint attributes);
            void GetCount(out uint count);
            void GetItemAt(uint index, out IShellItem item);
            void EnumItems(out IntPtr items);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr bindContext, ref Guid handler, ref Guid interfaceId, out IntPtr result);
            void GetParent(out IShellItem parent);
            void GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string name);
            void GetAttributes(uint mask, out uint attributes);
            void Compare(IShellItem other, uint hint, out int order);
        }
    }
}
