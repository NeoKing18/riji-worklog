<p align="center">
  <img src="desktop/assets/app-icon-512.png" width="112" height="112" alt="日迹 · 每日工作日志" />
</p>

<h1 align="center">日迹 · 每日工作日志 (Riji WorkLog)</h1>

<p align="center">
  <strong>纯本地 · 轻量秒开 · 自动顺延 · 自动快照备份 · 一键导出 Markdown / JSON</strong>
</p>

<p align="center">
  <img alt="License" src="https://img.shields.io/badge/License-GPLv3-blue.svg" />
  <img alt="Platform" src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20%7C%20Web-brightgreen.svg" />
  <img alt="Author" src="https://img.shields.io/badge/Author-Neo%20King-111827.svg" />
</p>

---

## ✨ 简介

**日迹 · 每日工作日志** 是一款面向日常办公场景打造的轻量级纯本地工作日志工具，同时提供 **约 1.2 MB 的 Windows 桌面安装版** 与 **零依赖单文件网页版**。  
所有数据完全保存在本地，无需登录注册、无需联网、无订阅付费，打开即记，查找与周报统计同样顺手。

---

## 🚀 核心功能

- **三大清晰工作栏目**
  - **今日待办**：记录今天计划要做的工作；点 `✓ 完成` 直接移入「今日工作」，点 `⏳ 待继续` 直接移入「未完成待继续」并自动标注 **`🗓 始于 YYYY-MM-DD`**。
  - **今日工作**：记录今天已经推进或完成的工作，支持直接随手补记；点 `⏳ 待继续` **原记录保留不挪走**，复制一条到「未完成待继续」并标注 **`🗓 始于 YYYY-MM-DD`**。
  - **未完成待继续**：集中管理待跟进事项，清晰显示开始日期与顺延天数。
  - **每日小结 / 随手记**：支持自动保存与三段式复盘模板一键插入。
- **未完成事项自动顺延（Rollover）**
  - 新的一天打开时，自动将上一个有记录工作日未完成的工作顺延至今日待办（跨周末同样适用），自动去重并展示 **已顺延天数**。
- **高效速记语法与模板**
  - 任意输入框直接支持 `#标签`、`!高/!中/!低`、`30m / 1.5h` 自动解析（例：`完成接口联调 #项目A !高 45m`）。
  - 支持自定义高频工作模板、卡片跨栏拖拽、浅色/深色主题切换、误删一键撤销。
- **全局查找与日历回溯**
  - 左侧迷你月历带状态圆点，点选日期秒看历史；`Ctrl + K` 全局瞬时搜索高亮匹配。
- **统计看板与一键周报**
  - 支持按本周 / 上周 / 本月 / 近 7 天 / 近 30 天 / 自定义区间统计完成率、累计耗时、每日产出趋势图、标签投入分布、近 12 周活跃度热力图与顺延提醒榜。
  - 一键生成结构化 **周报 / 阶段总结 Markdown**（支持按状态或按标签分组）。
- **桌面版自动存盘与定期快照备份**
  - **Windows 桌面版**：所有记录实时原子写入安装目录下的 `data/worklog.json`，并每日自动留存历史快照至 `backups/`（最多自动保留 30 份）；支持右下角托盘常驻、开机自启与 **`Alt + J` 全局快捷键秒开**。
  - **灵活导出与迁移**：支持按任意日期区间导出 Markdown（逐日详情版 / 周报汇总版）、JSON 备份与合并恢复、以及内嵌全部历史记录的单文件 HTML。

---

## 📦 下载与安装

前往右侧 **[Releases](../../releases)** 页面下载最新版本：

1. **Windows 正式安装包（推荐）**：下载 `日迹工作日志_安装包_v1.2.exe`（约 1.2 MB）
   - 无需管理员权限，自动安装到独立文件夹并创建干净的桌面快捷方式与开始菜单入口。
   - 覆盖升级自动保留原有 `data/` 与 `backups/` 历史数据；卸载时默认询问保留数据。
2. **绿色免安装单文件**：下载 `日迹工作日志.exe`（约 1.1 MB）直接运行。
3. **纯网页版**：直接下载本仓库 `web/worklog.html` 双击用 Edge / Chrome 打开即可使用。

> 运行环境：Windows 10 / 11（系统自带 Microsoft Edge WebView2）。

---

## ⌨️ 常用快捷键

| 快捷键 | 功能 |
| :--- | :--- |
| `Alt + J` | （桌面版全局）随时呼出 / 隐藏工作日志窗口并聚焦速记框 |
| `/` 或 `Alt + N` | 聚焦顶部快捷录入框 |
| `Ctrl + K` | 打开全局查找 |
| `Alt + ←` / `Alt + →` | 切换前一天 / 后一天 |
| `Alt + T` | 回到今天 |
| `Alt + S` | 查看统计与周报 |
| `Alt + E` | 打开导出与备份 |

---

## 🛠️ 从源码编译（Windows）

无需安装 Visual Studio 或 Electron，仅使用 Windows 自带的 `.NET Framework 4.x` 编译器（`csc.exe`）与 PowerShell 即可编译：

```powershell
# 克隆仓库
git clone https://github.com/NeoKing18/riji-worklog.git
cd riji-worklog

# 一键编译主程序与 Windows 安装包（首次运行会自动下载官方 Microsoft WebView2 SDK）
powershell -ExecutionPolicy Bypass -File .\desktop\build.ps1
```

编译产物位于 `desktop\dist\`：
- `desktop\dist\日迹工作日志.exe`
- `desktop\dist\日迹工作日志_安装包_v1.2.exe`

---

## 📂 目录结构

```text
riji-worklog/
├── web/
│   └── worklog.html           # 完整前端与双模桌面桥接代码
├── desktop/
│   ├── src/
│   │   ├── Program.cs         # Windows 桌面主程序（WebView2 + 托盘 + 热键 + 原子存盘）
│   │   └── Setup.cs           # Windows 图形化安装向导源码
│   ├── assets/                # 应用图标与开发者署名 LOGO
│   └── build.ps1              # 一键编译脚本
├── LICENSE                    # GNU General Public License v3.0
└── README.md
```

---

## 👤 开发者

<p align="left">
  <img src="desktop/assets/logo-128.png" width="32" height="32" align="absmiddle" alt="Neo King" />
  &nbsp;<strong>Developed by Neo King</strong>
</p>

## 📄 开源协议

本项目基于 **GNU General Public License v3.0 (GPL-3.0)** 开源，详见 [LICENSE](LICENSE)。
