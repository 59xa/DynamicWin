using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace DynamicWin.Utils
{

    public class StartupShortcutManager
    {
        private static string GetStartupFolderPath()
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        }

        private static string GetShortcutPath(string shortcutName)
        {
            return Path.Combine(GetStartupFolderPath(), $"{shortcutName}.lnk");
        }

        public static void CreateShortcut()
        {
            string appPath = Path.GetFileName(Process.GetCurrentProcess().MainModule.FileName);
            string shortcutPath = GetShortcutPath(appPath);

            if (System.IO.File.Exists(shortcutPath))
            {
                Console.WriteLine("Shortcut already exists.");
                return;
            }

            string exePath = Process.GetCurrentProcess().MainModule.FileName;

            Type shellType = Type.GetTypeFromProgID("WScript.Shell")
                ?? throw new InvalidOperationException("Windows Script Host is unavailable.");
            object shell = Activator.CreateInstance(shellType)
                ?? throw new InvalidOperationException("Could not create the Windows Script Host object.");
            object? shortcut = null;

            try
            {
                dynamic automation = shell;
                shortcut = automation.CreateShortcut(shortcutPath);
                dynamic shortcutAutomation = shortcut;
                shortcutAutomation.TargetPath = exePath;
                shortcutAutomation.WorkingDirectory = Path.GetDirectoryName(exePath);
                shortcutAutomation.Description = "Launches the app on system startup.";
                shortcutAutomation.Save();
            }
            finally
            {
                if (shortcut != null && Marshal.IsComObject(shortcut))
                    Marshal.FinalReleaseComObject(shortcut);
                if (Marshal.IsComObject(shell))
                    Marshal.FinalReleaseComObject(shell);
            }

            Console.WriteLine("Shortcut created successfully.");
        }

        public static bool RemoveShortcut()
        {
            string appPath = Path.GetFileName(Process.GetCurrentProcess().MainModule.FileName);
            string shortcutPath = GetShortcutPath(appPath);

            if (System.IO.File.Exists(shortcutPath))
            {
                System.IO.File.Delete(shortcutPath);
                Console.WriteLine("Shortcut removed successfully.");
                return true;
            }

            Console.WriteLine("Shortcut does not exist.");
            return false;
        }
    }

}
