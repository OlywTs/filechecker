# 文件考古者（File Archaeologist）

把整个磁盘的文件分布，画成一条可以往下挖的「地质岩层图」——每一层是一段时间，越往下越久远；层越厚，那阵子产生的文件越多。

纯原生 Windows 小工具，单 exe、无第三方依赖、不联网、不读文件内容，只统计文件名 / 大小 / 修改时间。

## 功能

- **盘符自选**：扫描任意固定盘 / 可移动盘，或用户主目录
- **连续岩层**：整段时间轴是一整块岩石，颜色自上而下由浅到深；提示线分段（近 1 个月 / 1–3 月 / 3–6 月 / 6–12 月 / 之后按年），段越深越久远
- **真石头质感**：岩块贴的是真实岩石材质（暖赭石调），叠了沉积层理线、小碎石，还随机嵌着菊石 / 贝壳 / 三叶虫的化石印痕
- **类型比例条**：每段右侧一条彩色比例条，10 类文件类型各自占多少一目了然
- **排序与筛选**：右侧清单可按「大小 / 时间 / 类型」排序，点类型图例只看某一类（再点一次取消）
- **类型占比饼图**：左上角常驻甜甜圈图，按「体积」统计整个盘里 10 类文件各占百分之多少（图例取最大的 5 类，其余合并成「其余」）
- **日期钉**：在岩层上点一下，就钉住那一刻的日期（红色提示线 + 日期牌），鼠标移开也不消失，点别处才换
- **拖动日期线**：左键按住岩层上下拖，判定线跟着鼠标走，日期牌和右侧清单实时更新；拖到上下边缘会自动滚动
- **摊开清单**：点任意一段，右侧摊开该时间段的文件列表（类型徽章 + 文件名 + 大小 + 多久没动）
- **打开 / 定位**：双击用默认程序打开文件，右键「在资源管理器中显示」定位到文件
- **扫描缓存**：扫完结果存本地，下次秒开；工具栏可一键「清除缓存」（缓存格式升到 FA2，旧缓存会自动重扫一次）
- **扫得快**：磁盘枚举走 `FindFirstFileEx` 批量读取（一次拿齐名字/大小/时间），61 万个文件约 3 秒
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
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /out:FileArchaeologist.exe /optimize+ /win32icon:assets\app.ico /resource:assets\strata.jpg,FileArchaeologist.strata.jpg /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /recurse:src\*.cs
```

> `/resource:assets\strata.jpg` 这一步不能省——岩石材质是**嵌进 exe** 的，少了它程序照样能跑，但岩层会退回纯色渐变。
> `/win32icon:assets\app.ico` 给 exe 加图标（像素风镐头）；版本信息在 `src/AssemblyInfo.cs` 里改。

## 技术栈

- C# / WinForms（.NET Framework 4.x，C# 5 语法）
- 命令行 `csc` 编译，单 exe，零依赖
- 岩石材质来自 [ambientCG](https://ambientcg.com/)（CC0），编译期嵌入，详见 [assets/README.md](assets/README.md)

## 目录结构

```
src/
  Program.cs         入口（含 DPI-aware 声明，高 DPI 下文字不发糊）
  AssemblyInfo.cs    版本信息（v2.0.0）
  MainForm.cs        生命周期、布局、扫描控制、图层构建、交互、材质加载
  MainForm.Paint.cs  全部绘制（岩层材质、层理化石、日期钉、面板、盘容量牌）
  MainForm.Open.cs   打开文件 / 资源管理器定位
  Scanner.cs         多线程磁盘扫描
  Cache.cs           缓存读写（存 %LOCALAPPDATA%\FileArchaeologist\cache.dat）
  Models.cs          数据模型
  Types.cs           文件类型 10 大类
  Palette.cs         配色
assets/
  strata.jpg         岩石材质（编译时用 /resource 嵌进 exe）
  app.ico            程序图标（像素风镐子凿石头，6 种尺寸）
```

## 许可

[MIT](LICENSE)
