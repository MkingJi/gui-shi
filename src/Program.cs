using System;
using System.Threading;
using System.Windows.Forms;

namespace GuiShi
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool startMinimized = args != null && Array.Exists(args, delegate(string a)
            {
                return string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase);
            });

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "GuiShi.AutoShutdown.SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    // 已有实例在运行：通知它显示主界面
                    IntPtr hwnd = NativeMethods.FindWindow(null, Theme.WindowTitle);
                    if (hwnd != IntPtr.Zero)
                        NativeMethods.PostMessage(hwnd, NativeMethods.WM_SHOW_MAIN, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(startMinimized));
            }
        }
    }
}
