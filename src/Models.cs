using System;
using System.Collections.Generic;

namespace FileArchaeologist
{
    class FileItem
    {
        public string Path;
        public long Size;
        public DateTime MTime;
        public int Type;
        public string Name
        {
            get { return System.IO.Path.GetFileName(Path); }
        }
    }

    class DayBucket
    {
        public int Day;              // yyyyMMdd
        public int Count;
        public long Bytes;
        public int[] Types = new int[10];
        public long[] TypeBytes = new long[10];
        public List<FileItem> Items = new List<FileItem>();
    }

    class ScanResult
    {
        public string Root = "";
        public DateTime ScanTime = DateTime.Now;
        public long TotalFiles;
        public long TotalBytes;
        public Dictionary<int, DayBucket> Days = new Dictionary<int, DayBucket>();
        public List<FileItem> Oldest = new List<FileItem>();
        public List<FileItem> Biggest = new List<FileItem>();
        public List<FileItem> BigFiles = new List<FileItem>();
    }

    class Layer
    {
        public DateTime Start;
        public DateTime End;
        public string Label = "";
        public string Sub = "";
        public int Gran;             // 0=日 1=周 2=月
        public int Count;
        public long Bytes;
        public int[] Types = new int[10];
        public List<FileItem> Items = new List<FileItem>();
    }

    // ── 时间分段（提示线分层用）──
    class Band
    {
        public string Label = "";
        public DateTime Newest;      // 段的新端（上）
        public DateTime Oldest;      // 段的旧端（下）
        public int Height;           // 像素高度
        public int Top;              // 内容内偏移
        public int Count;
        public int[] Types = new int[10];
    }

    class WorkerState
    {
        public Dictionary<int, DayBucket> Days = new Dictionary<int, DayBucket>();
        public List<FileItem> Oldest = new List<FileItem>();
        public List<FileItem> Biggest = new List<FileItem>();
        public List<FileItem> BigFiles = new List<FileItem>();
    }
}
