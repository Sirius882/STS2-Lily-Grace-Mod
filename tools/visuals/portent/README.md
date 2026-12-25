# 瓶中预言美术导出

定稿在 `artResources/Lily/DieModel`。直接打开其中的 Blender 文件即可改灯光、材质和渲染。以下流程只在重新生成几何或重新导出 UI 资源时使用。从工作区根目录运行，源文件无需保留任何缓存。

```powershell
$tools = 'myModresources/lily/tools/visuals/portent'
$python = '.venv/Scripts/python.exe'
$blender = 'C:/Program Files/Blender Foundation/Blender 5.2/blender.exe'
& $python "$tools/facets.py"
& $blender --background --factory-startup --python-exit-code 1 --python "$tools/die.py" -- --proof 1,9,20
& $blender --background --factory-startup --python-exit-code 1 --python "$tools/die.py"
& $python "$tools/interface.py"
```

- Python 3.12 使用 Pillow、NumPy、fontTools 和 Shapely 2.1。数字轮廓来自本机 Cambria Bold。运行 `facets.py` 会在 `.cache/lily-portent` 重建中间网格并检查封闭性。
- Blender 5.2 的 `--proof` 仅向缓存输出小样。省略它会重建并覆盖定稿模型、面表和 20 张透明母图。渲染时自动选择本机 RX 9070 XT，传入 `-- --cpu` 可改用 CPU。
- `interface.py` 使用原画 `artResources/Lily/relics/盛放的百合.png`、20 张母图和卡框配色，生成九切片底板、等待态短底板、星盘、384 像素骰子和总览。保留已有 Godot 的 `.import` 文件，其缩小采样使用 mipmaps。
- 打包使用莉莉仓库的 `pack_lily_fit_beta.bat`。无需为单独修改 HUD 代码重新生成几何或图片。
