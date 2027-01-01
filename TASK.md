# 《露台落珠》— B2 Unity · 物理解谜 · 中等（#05915）

## 1. 任务目标与工程布局
基于 **Unity `6000.7.1f1`**（2D 物理）交付一道完整、可玩、可双端构建、可自动化验收的物理解谜题《露台落珠》（Terrace Marbles）。玩家在傍晚露台场景中摆放木板、弹簧垫与配重块，按固定物理步长释放一颗 `1 kg` 玻璃珠，将其平稳送入花盆旁的陶盏中。

### 仓库目录契约
- `brief/`：`brief.md`（原始需求）、`revisions.md`（两轮改版记录：R1 陶盏由碰触过关改为低速停留判定；R2 L4 压力板增加承重进度环）、`dev_trace.md`（AI 开发轨迹与试玩反馈）
- `starter/`：起始 Unity `6000.7.1f1` 工程（含场景、程序化美术与音效、6 关 JSON、`Marble.Runtime` 公开接口骨架与未完成空实现，执行行为测试必须失败返回退出码 `1`）
- `reference/`：完整参考 Unity `6000.7.1f1` 工程（`Marble.Runtime`、`Marble.Tests.EditMode`、`Marble.Tests.PlayMode`、`Assets/StreamingAssets/levels/L01..L06.json`）
- `alt_solution/`：独立备选实现补丁/脚本（将 `PressurePlate` 由碰撞回调改为 `Physics2D.OverlapBox` 逐步汇总质量），接入同一套行为测试须 `100%` 通过
- `mutants/`：5 个变异补丁（每个必须被至少一条自动化测试拦截返回退出码 `1`）：
  1. `m1_plate_no_duration`：压力板不计持续时间（1 步即开）
  2. `m2_goal_no_speed_check`：陶盏只看进入不看速度/停留步数
  3. `m3_reset_keep_joint`：重开未复位跷跷板关节角
  4. `m4_inventory_no_limit`：库存上限未校验
  5. `m5_variable_dt_physics`：按渲染帧间隔直接推进物理导致 30/144 FPS 步数分叉
- `agent/`：`PROTOCOL.md`（`-agentScript moves.jsonl -report out.json` 指令协议：`observe / place / rotate / remove / run / reset`）、`rubric.md`（100 分制：过关数 60 / 道具经济性 20 / 无非法指令 10 / 依失败原因调整 10）、`sample_moves/`（6 关示例脚本与报告）
- `builds/`：`Windows/`（Win64 独立可执行包）与 `WebGL/`（WebGL 构建 + 播放检查）
- `tools/`：`check_layout.py`、`check_trace.py`、`check_sources.py`、`build.ps1`、`test.ps1`、`play.ps1`、`mutants.ps1`、`verify_webgl.mjs`
- `docs/`：`traceability.csv`（每条需求对应测试名与达标值，空项即失败）
- 根目录：`README.md`、`SOURCES.md`、`LICENSE`、`LICENSE_AND_PROVENANCE.md`、`PROVENANCE_MANIFEST.json`

## 2. 六关设计与核心物理耦合数值
- **6 关递进教学**（`L01..L06.json`，schema `{id, fixed[], inventory{}, par, solution[], decoys[]}`）：
  - `L01` 坡度与滚动；`L02` 弹簧反弹越沟；`L03` 跷跷板力矩平衡；`L04` 压力板持续承重开门；`L05` 反弹接杠杆；`L06` 全机制组合（至少 2 条可行路线）。
- **核心数值契约**：
  - **状态机**：`Boot → Build → Simulate → Win | Fail → Build`（`Simulate` 可 `Pause`，仅 `Build` 允许摆放/旋转/移除）。
  - **固定步长物理**：`Physics2D.simulationMode = SimulationMode2D.Script`，`SimClock` 累加帧时间后按 `0.02s` 步长调用 `Physics2D.Simulate(0.02f)`；重开时按固定顺序销毁并重建刚体，彻底复位速度与关节角。
  - **木板**：角度按 `15°` 吸附，摩擦系数 `0.4`，与固定物重叠拒绝放置并返回错误码（如 `OVERLAP_FIXED`）；超库存返回 `INVENTORY_EMPTY`。
  - **跷跷板**：`HingeJoint2D` 限位 `±20°`，配重 `1 / 2 / 4 kg`，力臂槽位 `0.5 / 1.0 / 1.5 m`，玻璃珠 `1 kg`，两侧力矩 `m × d` 决定倒向。
  - **弹簧垫**：沿法线反弹，出射法向速度 `= min(9.0, 0.9 * 入射法向速度)`，切向速度保持。
  - **压力板**：板上总质量 `>= 1.5 kg` 且连续 `0.2s`（`10` 个物理步）才开门（第 9 步仍关闭，第 10 步打开）；单颗 `1 kg` 玻璃珠不足以触发，需配重配合。
  - **陶盏过关判定**：玻璃珠在触发区内且速度 `< 0.3 m/s` 连续 `25` 个物理步才算过关；高速掠过（如 `1 m/s`）不结算。
  - **失败判定**：出界、全体刚体休眠超过 `2s`，或超过 `750` 步（`15s`）超时。
  - **扰动鲁棒性**：每关 `solution` 在坐标 `±0.05 m`（角度吸附不变）的 9 组扰动下至少 `7/9` 过关；每关至少 `2` 个 `decoys` 必须失败；连续重开 20 次结局完全一致。

## 3. 命令行与验证标准
所有工具脚本成功返回退出码 `0`，任一失败返回退出码 `1`；所有 Unity 命令行调用必须加 `-batchmode -nographics`，**严禁将 `-runTests` 与 `-quit` 联用**：
1. `python tools/check_layout.py`
2. `python tools/check_trace.py`
3. `python tools/check_sources.py`
4. `powershell -File tools/test.ps1 -Project reference`（解析 NUnit XML 确认用例数 `> 0` 且 `0` 失败）
5. `powershell -File tools/test.ps1 -Project starter`（验证 `starter/` 行为测试按预期失败）
6. `powershell -File tools/mutants.ps1`（验证 5 个变异负例全部被测出 + 备选实现 `alt_solution/` 全绿）
7. `powershell -File tools/build.ps1 -Targets Windows,WebGL`
8. `powershell -File tools/play.ps1 -All`（Windows 构建 `-agentScript` 6 关全通 + Playwright 无头 Chromium 验证 WebGL 首关可交互且零控制台报错）
