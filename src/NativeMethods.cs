using System;
using System.Runtime.InteropServices;

namespace GuiShi
{
    internal static class NativeMethods
    {
        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int HTCAPTION = 2;
        public const int WM_SHOW_MAIN = 0x8001;
        public const int WM_SETREDRAW = 0x000B;
        public const int EM_SETCUEBANNER = 0x1501;
        public const int CS_DROPSHADOW = 0x20000;

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("psapi.dll")]
        private static extern bool EmptyWorkingSet(IntPtr hProcess);

        /// <summary>隐藏到托盘后释放工作集页面，进一步降低常驻内存</summary>
        public static void TrimWorkingSet()
        {
            try { EmptyWorkingSet(GetCurrentProcess()); } catch { }
        }

        public static void SetCueBanner(IntPtr editHandle, string text)
        {
            // wParam = 1 表示即使控件获得焦点也显示提示文字
            SendMessage(editHandle, EM_SETCUEBANNER, (IntPtr)1, text);
        }
    }
}
