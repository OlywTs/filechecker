# 文件考古者（File Archaeologist）

把整个磁盘的文件分布，画成一条可以往下挖的「地质岩层图」——每一层是一段时间，越往下越久远；层越厚，那阵子产生的文件越多。

纯原生 Windows 小工具，单 exe、无第三方依赖、不联网、不读文件内容，只统计文件名 / 大小 / 修改时间。

## 功能

- **盘符自选**：扫描任意固定盘 / 可移动盘，或用户主目录
- **岩层时间轴**：近 90 天按「周」、3 年内按「月」、更早按「年」分层堆叠
- **类型比例条**：每层右侧一条彩色比例条，10 类文件类型各自占多少一目了然
- **悬停高亮**：鼠标滑过某一层，该层会发亮，并弹出概要（时间段、文件数、体积、主要类型）
- **摊开清单**：点任意一层，右侧摊开该时间段的文件列表（类型徽章 + 文件名 + 大小 + 多久没动）
- **打开 / 定位**：双击用默认程序打开文件，右键「在资源管理器中显示」定位到文件
- **扫描缓存**：扫完结果存本地，下次秒开；工具栏可一键「清除缓存」
- **可取消**：扫描进行中可随时点「取消扫描」停止

## 使用方法

1. 编译（见下）或从 [Releases](../../releases) 下载 `FileArchaeologist.exe`
2. 双击运行
3. 选一个盘，点「开始挖掘」
4. 第一次要扫几分钟，之后走缓存秒开

> 需要 Windows 10 / 11（自带 .NET Framework 4.x）。无代码签名，SmartScreen 提示「未知发布者」时点「仍要运行」即可。

## 构建

需要 Windows 自带的 `csc.exe`（.NET Framework 4.x，无需安装 SDK）。

**方式一**：双击 `build.bat`

**方式二**：命令行手动执行

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /out:FileArchaeologist.exe /optimize+ /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /recurse:src\*.cs
```

## 技术栈

- C# / WinForms（.NET Framework 4.x，C# 5 语法）
- 命令行 `csc` 编译，单 exe，零依赖

## 目录结构

```
src/
  Program.cs         入口（含 DPI-aware 声明，高 DPI 下文字不发糊）
  MainForm.cs        生命周期、布局、扫描控制、图层构建、交互
  MainForm.Paint.cs  全部绘制（岩层图、时间轴、面板、悬停框）
  MainForm.Open.cs   打开文件 / 资源管理器定位
  Scanner.cs         多线程磁盘扫描
  Cache.cs           缓存读写（存 %LOCALAPPDATA%\FileArchaeologist\cache.dat）
  Models.cs          数据模型
  Types.cs           文件类型 10 大类
  Palette.cs         配色
```

## 许可

[MIT](LICENSE)
