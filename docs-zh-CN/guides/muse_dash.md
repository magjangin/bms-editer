[한국어](../../docs/guides/muse_dash.md) · [English](../../docs-en/guides/muse_dash.md) · [日本語](../../docs-ja/guides/muse_dash.md) · [简体中文](../../docs-zh-CN/guides/muse_dash.md)

> 本文档为韩语原版的翻译。

# [停止支持] Muse Dash（喵斯快跑）BMS 编写与联动指南

> [!CAUTION]
> **🚫 不纳入官方支持与制谱范围**  
> 由于 Muse Dash 采用文件名前 6 位数字 UID 指定对象、以及基于通道内出现顺序（奇数=起点，偶数=终点）的配对规则，**制谱与调试难度极高。**  
> 尤其是在中间哪怕只增删修改一个音符，都会引发后续所有长按起止反转的连锁传播（Cascade）问题，实测仅编写 340 个音符就需要约 4 小时以上，实用性受限明显。  
> 因此已从 **BMS Editer 的官方支持与制谱对象中移除**。  
> *（本文档仅作为模组规范与技术归档保留。）*

---

## 🎵 1. Muse Dash 通道映射（`ChannelToLaneMap`）

Muse Dash 模组解析器将 BMS 通道分类为游戏内的 2 条轨道（地面/空中）以及 Boss 事件轨道。

| BMS Editer 轨道 ID | BMS 通道 | `BmsLane` 枚举 | 作用与游戏内对象 |
|:---:|:---:|:---:|:---|
| **13** | `#xxx13` | **`BmsLane.Note`** | **地面 / 空中普通对象轨道（主通道）** |
| **14** | `#xxx14` | **`BmsLane.Note`** | **双押（Dual）或追加对象轨道** |
| *（特殊）* | `#xxx15` | **`BmsLane.BossInOut`** | **Boss 登场与退场事件** |
| **18** | `#xxx18` | **`BmsLane.BossAction`** | **Boss 攻击动作 / 弹幕发射轨道** |

---

## 🏷️ 2. 通过 `#WAV` 文件名 6 位 UID 指定对象种类

Muse Dash 通过 **`#WAV` 文件名开头的 6 位数字 UID** 来指定要打击的怪物或障碍物种类。

### 2.1 前缀（Prefix）优先映射（前 4 位）
* `0002xx`：**体力恢复红心（HP / Heart）**（音效：`sfx_hp`）
* `0003xx`：**音符 / 得分音符（Score Note）**（音效：`sfx_score`）
* `0004xx`：**场景切换开关（Scene Switch）**

### 2.2 UID 第 2~3 位（`xx`）对象类型映射
* `xx02xx`：**长条音符（Hold / Long Note）**（`NoteType = 3`）
* `xx03xx` 或 `xx09xx`：**障碍物 / 齿轮（Boss Gear / Obstacle）**（`NoteType = 2`）
* `xx04xx`：**沙包 / 连打怪物（Sandbag / Multi-hit）**（`NoteType = 8`）
* `xx17xx`：**幽灵怪物（Ghost）**（`NoteType = 4`）
* 其他：**普通怪物（Normal Note）**（`NoteType = 1`）

### 2.3 偏移增量时间（`_dt`）选项
可在文件名末尾附加 `_dt[秒]` 来设置微小偏移（例如：`051001_dt0.7.wav`）。

---

## 🥊 3. 长条（Hold）与沙包（Sandbag）编写规则（`BmsNoteMatcher`）

* **奇数个 = 起点（Start），偶数个 = 终点（End）**：
  * 在同一通道内，当出现被归类为 `NoteType = 3`（长条）或 `NoteType = 8`（沙包）的键音时，第一个音符作为起点，紧接着出现的下一个同类音符自动匹配为终点。
  * 匹配完成后会自动计算两个音符之间的时间差（`Duration`）与刻长度（`LengthInTicks`）并注入游戏。

---

## ⏱️ 4. 时间计算公式与 BPM 变更规则

* **基本刻时间公式**：
  $$\text{time += (tick\_delta)} \times 4 \times \frac{60}{\text{BPM}} \quad \left(\text{即 } \text{tick} \times \frac{240}{\text{BPM}}\right)$$
* **BPM 变更写法**：
  * 【重要】**不支持通道 03（直接 BPM 变更）。** 使用通道 03 会输出警告日志并被忽略。
  * 若要在曲中变更 BPM，必须先**声明 `#BPMxx [数值]`，再使用 `#xxx08:[代码]` 通道**。
  * BMS Editer 目前**没有输入曲中 BPM 变更的功能**。用文本编辑器写入 `#BPMxx` + `#xxx08:` 行后，编辑器会读取并反映到网格，并在保存时按原文写回。用通道 `03` 写的 BPM 变化虽然编辑器能读取，但本游戏会忽略，请改为 `08`。

---

## 📝 5. Muse Dash 实际 BMS 文本示例

```bms
#TITLE Muse Dash Custom Track
#ARTIST Modder
#BPM 135
#BPM01 160

* WAV 定义：用前 6 位 UID 指定怪物形态
#WAV01 010101_small_ground.wav    <-- 普通地面怪物
#WAV02 010201_hold_ground.wav     <-- 地面长条（第 2~3 位为 02）
#WAV03 010401_sandbag.wav         <-- 沙包（第 2~3 位为 04）
#WAV04 000201_hp_heart.wav        <-- 红心（前 4 位为 0002）

* 小节 001：地面怪物单按与长条（13 号通道）
#00113:0100020000000200

* 小节 002：通过 08 通道加速至 BPM 160
#00208:01000000
```
