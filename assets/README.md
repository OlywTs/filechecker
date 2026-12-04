# 素材说明

`strata.jpg` —— 岩层背景纹理，512×512，编译时用 `/resource` 嵌进 exe（不落地成独立文件）。

- 来源：[ambientCG](https://ambientcg.com/) 的 **Rock030** 材质，CC0（公共领域），无需署名。
- 处理：取 1K Color 贴图缩到 512×512，把亮度重映射到暖赭石色阶（暗 `#442C1E` → 亮 `#EEDEBE`），
  JPEG 质量 78，约 52 KB。
- 运行时再叠 58%→68% 不透明度＋一层竖向阴影，所以最终看到的明暗不完全等于原图。

想换石头：从 ambientCG 下任意 Rock/Ground 类的 1K Color 贴图，按同样的暖色映射处理后覆盖本文件，
重新跑 `build.bat` 即可。代码里读的资源名固定为 `FileArchaeologist.strata.jpg`。
