# 试玩协议（`-agentScript`）

## 命令行

```
TerraceMarbles.exe -batchmode -nographics -agentScript <moves.jsonl> -report <out.json> [-logFile <log>]
```

进程读取脚本、按行执行、写出报告后退出。不创建可见窗口。

| 退出码 | 含义 |
| --- | --- |
| `0` | 脚本里载入过的每一关，最后一次 `run` 都过关，且没有非法指令 |
| `1` | 有关卡未过关、没有载入任何关卡、出现非法指令，或脚本无法读取 |

## 指令

脚本是 UTF-8 JSONL，每行一个对象，空行跳过。

| 指令 | 字段 | 说明 |
| --- | --- | --- |
| `reset` | `level`（可选，`L01`..`L06`） | 带 `level` 时载入该关；不带时回到摆放态并保留已摆道具 |
| `observe` | 无 | 返回关卡固定物、剩余库存、已摆道具、状态和上次失败原因 |
| `place` | `item`, `x`, `y`, `angle`（可选） | `item` 为 `plank` `spring` `weight1` `weight2` `weight4`；成功后返回 `id` |
| `rotate` | `id`, `angle` | 角度按 15° 吸附 |
| `remove` | `id` | 取回道具 |
| `run` | 无 | 释放玻璃珠并按 0.02 s 步长模拟到过关或失败 |

`run` 之后状态为 `Win` 或 `Fail`。要继续摆放，先发一条不带 `level` 的 `reset`。

配重块放在跷跷板槽位 0.3 单位以内时会吸附到槽位。槽位在横梁下方 0.36 处，水平距支点 ±0.5 / ±1.0 / ±1.5。

## 返回码

`OK`、`NOT_IN_BUILD`、`UNKNOWN_ITEM`、`INVENTORY_EMPTY`、`OVERLAP_FIXED`、`OVERLAP_ITEM`、`OUT_OF_BOUNDS`、`SLOT_OCCUPIED`、`NOT_FOUND`、`NO_LEVEL`、`UNKNOWN_COMMAND`、`BAD_COMMAND`，以及关卡载入错误码（`BAD_JSON`、`BAD_TYPE`、`MISSING_FIELD`、`OUT_OF_RANGE`、`UNKNOWN_FIXED`、`BAD_LAYOUT`）。

除 `OK` 以外的返回码都计为一次非法指令。

## 失败原因

| `reason` | 含义 |
| --- | --- |
| `OUT_OF_BOUNDS` | 珠子离开场地 |
| `ALL_ASLEEP` | 所有动态刚体休眠超过 100 步（2 s） |
| `TIMEOUT` | 达到 750 步（15 s） |

## 报告字段

`passed`、`illegalCommands`、`exitCode`、`score`、`scores[]`（每关分项）、`runs[]`（`level`、`result`、`reason`、`steps`、`itemsUsed`、`par`、`marble`）、`commands[]`（逐条指令与返回码）。报告不含时间戳和本机路径，同一脚本重复执行得到相同内容。
