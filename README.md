# 🌀 League Of Legends Things
<img width="1919" height="984" alt="image" src="https://github.com/user-attachments/assets/e2762327-5b47-4199-a236-6f004faba874" />


> **STILL W.I.P (开发中)** > *LoL-inspired mod for tModLoader.*

一款为 tModLoader 设计的、灵感源自《英雄联盟》的杂项模组。
目前仅实现了部分符文，后面可能会实现一些boss或是武器等。


---

## 🌍 English

### Key Features
* **Rune System:** Includes Keystones and minor runes inspired by League of Legends.
* **Custom UI:** Dedicated interface for rune selection and detailed descriptions.
* **Immersive Experience:** Includes custom visual effects and SFX feedback when runes proc.
* **Upcoming*:** Bosses, weapons, etc.

### Notes
* **Compatibility:** Full support for both Single-player and Multiplayer(maybe).
* **Balancing:** Stats and mechanics are subject to change for better gameplay balance.
* **IT'S OP RIGHT NOW**

---

## 🏮 中文介绍

### 核心功能
* **符文系统：** 深度参考《英雄联盟》设计的基石符文与普通符文组合。
* **内置界面：** 拥有自定义的符文选择面板，包含详细的中文说明。
* **反馈效果：** 符文触发时带有专属的视觉特效与音效反馈。
* **大饼🫓：** Boss，武器等。

### 说明事项
* **模式支持：** 完美适配单人模式与多人联机（或许吧）。
* **持续更新：** 为了游戏体验，数值可能会在后续版本中持续调整。
* **现在很超模**

## 🏹 臻冰之弓 · 四阶升级线

按 Terraria 阶段配套艾希皮肤，臻冰之弓现在可以从困难模式前一路升级到月后终盘：

| 阶段 | 武器 | 艾希皮肤 | 核心特性 |
|---|---|---|---|
| 困难模式前 | **臻冰之弓** | 经典艾希 | 36 伤害，游侠专注 / Q 五连射 |
| 困难模式早期 | **女皇·臻冰之弓** | 女皇 艾希 | 64 伤害，穿透 2，霜火 + 减速 |
| 月亮领主前 | **西部天使·臻冰之弓** | 西部天使 艾希 | 120 伤害，穿透 3，点燃 + 日耀灼烧 |
| 月亮领主后 | **掠星女皇·臻冰之弓** | 掠星女皇 艾希 | 210 伤害，穿透 5 + 15 破甲，Q 七连星矢，星蚀 / 日耀 / 霜冻 |

四阶共用游侠专注与右键 Q 机制；贴图统一 50×80，握把对准手心。完整属性表、合成配方、阶段可达性与代码结构见 **[ASHE_TRUE_ICE_BOW_TIERS.md](./ASHE_TRUE_ICE_BOW_TIERS.md)**。

> **Q 反滥用（2026-12-22 深夜追加）**：单次实际受伤 **> 50** 或 **连续两轮 Q 齐射未命中** → 立即打断连射、清空专注并进入 **5 秒 Q 冷却**（轻伤仍断 Q 但不追加冷却；重击即使当时未开 Q 也会触发冷却）。判定口径、轮次追踪与验证状态见 **[ASHE_TRUE_ICE_BOW_TIERS.md](./ASHE_TRUE_ICE_BOW_TIERS.md)** 第 8 节。
> 冷却期间普攻可继续叠层，但**不会提前进入就绪/播放就绪音效**；冷却结束当帧若已保持 4 层才正式就绪并播放音效。

---

## 🛠️ Credits
> **tModLoader LeagueOfLegendThings** > **Developed By:** PeanutsLOL & GitHub Copilot
>
> **Thanks for Riot Games gave us such a game to play**
