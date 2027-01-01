# 露台落珠（Terrace Marbles）

B2 Unity 物理解谜，`#14927` / `#05915`。Unity `6000.7.1f1`，2D 物理。

## 操作

| 操作 | 按键 |
| --- | --- |
| 选道具并放置 | 点上方按钮，再点场地 |
| 旋转 15° | `Q` / `E` 或滚轮 |
| 移除道具 | 右键点道具 |
| 释放 / 暂停 / 重开 / 回选关 | `Space` / `P` / `R` / `Esc`（也有按钮） |

配重块放在跷跷板横梁下方 0.36 处、距支点 0.5 / 1.0 / 1.5 m 附近会挂进槽位。界面文字是英文，因为 WebGL 下内置字体显示不了中文。

## 目录

`reference/` 参考工程；`starter/` 起始工程（六个规则文件为空实现）；`alt_solution/` 压力板备选实现；`mutants/` 5 个变异补丁；`agent/` 试玩协议、评分和样例；`builds/` 两端构建；`tools/` 验收脚本；`docs/traceability.csv` 需求对照；`brief/` 需求与开发记录。

## 验收命令

在仓库根目录依次执行。Unity 不在默认位置时设置环境变量 `UNITY_EXE`。

```powershell
python tools/check_layout.py
python tools/check_trace.py
python tools/check_sources.py
powershell -ExecutionPolicy Bypass -File tools/test.ps1 -Project reference
powershell -ExecutionPolicy Bypass -File tools/test.ps1 -Project starter   # 预期退出码 1
powershell -ExecutionPolicy Bypass -File tools/mutants.ps1
powershell -ExecutionPolicy Bypass -File tools/build.ps1 -Targets Windows,WebGL
powershell -ExecutionPolicy Bypass -File tools/play.ps1 -All
```

所有 Unity 调用都带 `-batchmode -nographics`；`-runTests` 不与 `-quit` 同用；浏览器验证用无头模式。`play.ps1` 首次运行会用 npm 在 `tools/` 下安装 Playwright（需要网络），并重写 `agent/sample_moves/*.report.json`。

修改过清单内的文件后，运行 `python tools/check_sources.py --write` 更新哈希。

## 实现要点

- 物理只在 `Simulate` 状态由 `SimClock` 按 0.02 s 推进；每次重开按固定顺序销毁并重建整个场景。
- 扰动的定义：对一条解法里的所有道具施加同一偏移，`dx, dy ∈ {-0.05, 0, +0.05}`，共 9 组。挂进槽位的配重会吸附回槽位，偏移对它不起作用。
- L06 的第二条路线写在可选字段 `altSolutions` 里，是对关卡 schema 的扩展。
- 压力板只统计直接接触板面的刚体，叠在配重块上的物体不计入。

## 验证范围与环境说明

- 自动化验证覆盖 EditMode/PlayMode 81 项测试、5 个变异负例、备选实现、Windows 6 关无头代理试玩与 WebGL 无头浏览器首关交互（另对 L01、L03、L04、L06 导出截图核查画面）；交互与音效体验可直接运行 `builds/Windows/` 或静态托管 `builds/WebGL/` 复核。
- 承重圆环、虚影、角度读数和轨迹虚线没有自动化断言。
- 跷跷板配重的重心按支点高度计算，悬挂高度不参与力矩，方向完全由 `质量 × 水平力臂` 决定。
- 可玩性和扰动数值只在本机 x86-64 上验证。WebGL 自动验收只覆盖第 1 关；L03、L04、L06 另做过一次临时截图检查并过关，L04 步数比 Windows 版多 1 步。
- 评分的“依失败调整”项只检查失败后是否改过摆放。
