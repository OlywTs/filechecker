using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FileArchaeologist
{
    // ── 主窗口：打开 / 定位文件 ──────────────────────
    public partial class MainForm : Form
    {
        void OpenFile(FileItem it)
        {
            // 文档/图片/视频/音频/压缩包通常有默认程序，直接打开；其余类型定位更安全
            if (it.Type >= 0 && it.Type <= 4) TryOpen(it);
            else RevealFile(it);
        }

        void TryOpen(FileItem it)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(it.Path);
                psi.UseShellExecute = true;
                System.Diagnostics.Process.Start(psi);
            }
            catch { RevealFile(it); }
        }

        // 「在资源管理器中显示」：官方 shell API 选中文件，失败则回退打开父目录
        [DllImport("shell32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr ILCreateFromPath(string pszPath);
        [DllImport("shell32.dll")]
        static extern IntPtr ILFindLastID(IntPtr pidl);
        [DllImport("shell32.dll", SetLastError = true)]
        static extern int SHOpenFolderAndSelectItems(IntPtr pidlFolder, uint cidl, IntPtr[] apidl, uint dwFlags);
        [DllImport("shell32.dll")]
        static extern void ILFree(IntPtr pidl);

        void RevealFile(FileItem it)
        {
            try
            {
                string dir = System.IO.Path.GetDirectoryName(it.Path);
                IntPtr pidlDir = ILCreateFromPath(dir);
                IntPtr pidlFile = ILCreateFromPath(it.Path);
                if (pidlDir != IntPtr.Zero && pidlFile != IntPtr.Zero)
                {
                    IntPtr child = ILFindLastID(pidlFile);
                    int hr = SHOpenFolderAndSelectItems(pidlDir, 1, new IntPtr[] { child }, 0);
                    ILFree(pidlFile);
                    ILFree(pidlDir);
                    if (hr == 0) return;
                }
                else
                {
                    if (pidlDir != IntPtr.Zero) ILFree(pidlDir);
                    if (pidlFile != IntPtr.Zero) ILFree(pidlFile);
                }
            }
            catch { }
            // 回退：直接打开所在文件夹
            try { System.Diagnostics.Process.Start("explorer.exe", "\"" + System.IO.Path.GetDirectoryName(it.Path) + "\""); }
            catch { }
        }
    }
}
