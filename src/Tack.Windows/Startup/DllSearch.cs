using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.System.LibraryLoader;

namespace Tack.Windows.Startup;

/// <summary>
/// Makes Windows load DLLs only from the program's own folder and System32,
/// never from the current folder or PATH, so a planted DLL is never picked up.
/// Called before anything else runs.
/// </summary>
public static class DllSearch
{
    /// <summary>
    /// Locks the search down, first loading each of <paramref name="preload"/>
    /// that is there from the program's own folder by full path: a DLL that is
    /// looked for in a way the restricted search does not cover is then found.
    /// </summary>
    public static void Secure(params ReadOnlySpan<string> preload)
    {
        foreach (var name in preload)
        {
            var path = Path.Combine(AppContext.BaseDirectory, name);
            if (File.Exists(path))
            {
                NativeLibrary.Load(path);
            }
        }
        PInvoke.SetDefaultDllDirectories(LOAD_LIBRARY_FLAGS.LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
    }
}
