using System;
using System.Drawing;

namespace FileArchaeologist
{
    // ── 文件类型：十个大类 ─────────────────────────────
    static class Types
    {
        public static readonly string[] Names = { "文档", "图片", "视频", "音频", "压缩包", "程序", "快捷方式", "代码", "数据", "其他" };
        public static readonly Color[] Colors = {
            Color.FromArgb(66, 118, 176),
            Color.FromArgb(82, 148, 96),
            Color.FromArgb(170, 78, 112),
            Color.FromArgb(128, 96, 180),
            Color.FromArgb(204, 112, 44),
            Color.FromArgb(58, 88, 110),
            Color.FromArgb(40, 150, 158),
            Color.FromArgb(52, 140, 116),
            Color.FromArgb(182, 146, 52),
            Color.FromArgb(150, 144, 136)
        };

        public static int Classify(string ext)
        {
            if (ext == null) return 9;
            switch (ext.ToLowerInvariant())
            {
                case ".txt": case ".md": case ".rtf": case ".doc": case ".docx":
                case ".pdf": case ".xls": case ".xlsx": case ".ppt": case ".pptx":
                case ".odt": case ".ods": case ".wps": case ".epub": case ".mobi":
                    return 0;
                case ".jpg": case ".jpeg": case ".png": case ".gif": case ".bmp":
                case ".webp": case ".svg": case ".ico": case ".psd": case ".ai":
                case ".heic": case ".raw": case ".cr2": case ".tif": case ".tiff":
                    return 1;
                case ".mp4": case ".mkv": case ".avi": case ".mov": case ".wmv":
                case ".flv": case ".webm": case ".m4v": case ".mpg":
                case ".mpeg": case ".rmvb":
                    return 2;
                case ".mp3": case ".wav": case ".flac": case ".aac": case ".ogg":
                case ".m4a": case ".wma": case ".ape": case ".mid":
                    return 3;
                case ".zip": case ".rar": case ".7z": case ".tar": case ".gz":
                case ".bz2": case ".xz": case ".iso": case ".cab": case ".zst":
                    return 4;
                case ".exe": case ".msi": case ".bat": case ".cmd": case ".com":
                case ".jar": case ".apk": case ".appx": case ".msix":
                    return 5;
                case ".lnk": case ".url":
                    return 6;
                case ".cs": case ".js": case ".ts": case ".py": case ".java":
                case ".c": case ".cpp": case ".h": case ".hpp": case ".go":
                case ".rs": case ".php": case ".rb": case ".swift": case ".kt":
                case ".html": case ".htm": case ".css": case ".sh": case ".ps1":
                case ".vue": case ".jsx": case ".tsx": case ".lua":
                    return 7;
                case ".db": case ".sqlite": case ".sql": case ".csv": case ".json":
                case ".xml": case ".yaml": case ".yml": case ".bin": case ".dat":
                case ".log": case ".ini": case ".cfg": case ".toml":
                    return 8;
                default:
                    return 9;
            }
        }
    }
}
