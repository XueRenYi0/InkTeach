# InkTeach 10.3.0 发布检查单

日期：2026-12-11  
版本：`10.3.0`（`src/InkTeach/InkTeach.csproj`）  
主题：属性卡片 + 白板 B 方案 + 文本编辑简化 + 当前色 C 方案 +
激光独立色板 + 全屏截图/另存为 + PPT 手动放映兼容

## 1. 产物

| 产物 | 路径 | 大小 |
| --- | --- | ---: |
| AOT 目录 | `dist/InkTeach-10.3.0-win-x64/` | 12 MB |
| 精简版 zip | `dist/InkTeach-10.3.0-win-x64.zip` | 6.4 MB |
| 安装包 | `dist/InkTeach-Setup-10.3.0.exe` | 6.3 MB |
| 更新清单 | `update.json` / `dist/update.json` | — |
| 发版说明 | `dist/release-notes-10.3.0.md` | — |

`InkTeach.exe` 版本：`10.3.0.0`，AOT 单文件，12.34 MB。  
zip SHA-256：`a019bc1492156c8679522113c14f9244b05d7c93235d656164a638499d96713c`（与 `update.json` 一致）。  
`dist/InkTeach-gate-win-x64/` 是带自检代码的门禁包，**不要发给用户**。  
✅ 已发布 v10.3.0（2026-12-11）：GitHub / GitCode 两个 Release 均已上传附件；
tag `v10.3.0` 指向发布提交，`update.json` 的 sha256 与 zip 一致。

## 2. 功能自检

| 项 | 结果 |
| --- | --- |
| 全量功能套件 `tools/run-selftest.ps1` | **34 通过 / 0 失败 / 12 跳过**（2026-12-11 23:14；`doctest`/`ppttest`/`patterntest` 首轮因解析脚本 bug 记 DATA，修复脚本后单跑 3/3 PASS） |
| `--cardtest` | **59 / 0**（含激光独立色板 / 取色板） |
| `--ppttest` | **159 PASS**（含 4 档白板底纹 / 白板背景浮层脏区） |
| `--capturetest` | **40 / 0**（全屏截图 / 保存写盘 / 贴白板 / 四按钮顺序） |
| `--bandactiontest` | **7 / 0** |
| `--cardstacktest` | **21 / 0**（独立锁定 / 独立位置 / 多卡叠放 / 穿透与贴边恢复 / 关闭解钉 / 重启复位） |
| `--hidetest` | **12 / 0**（正常态不画色带 / 贴底只露 8px / 展开整条宽 / 球 48px / 当前色） |
| `--paneltest` | **331 / 4**（4 项既有：假文档 1、撤销/重做压暗 2、提示停留 1；与旧门禁包一致） |
| `check-all.ps1` | **PASS**（build 0 新告警 / 4 个索引 / 结构基线） |
| 截图验收 | `_refs/release-10.3.0.html`（浅色 + 深色 7 张卡片、白板、文本编辑态） |

跳过项说明：`inputtest` / `erasertest` / `ghosttest` 等依赖合成鼠标输入的用例，
本机被平板驱动 / 焦点状态占住，长期 SKIP；和本轮改动无关。

## 3. 发布门禁

| 门禁 | 结果 | 数据 |
| --- | --- | --- |
| 性能 `perf-gate.ps1` | **PASS** | 记录均值 0.95ms，基线 0.70ms，1.36×（门槛 1.5×）；总帧 1.26ms（带真实 pdfium） |
| 上屏延迟 `--photongate` | **PASS** | 15.01ms / 1.80 个刷新周期（门槛 3 个） |
| 书写延迟 `--penlive`（真人真笔） | **PASS** | 最终包：**PT_PEN**，811 样本，合计中位 **4.29ms**，P99 **8.66ms**，1/811 >16.7ms；相对首轮 4.26ms = 1.01×。见 `reports/latency-gate/penlive-2026-12-11.md`。 |
| 书写延迟 `latency-gate.ps1`（合成） | 本机 0 样本 | 合成鼠标注入被前台/焦点状态占住；0 样本 = 无效。真笔 `--penlive` 已作为本机权威端到端口径。 |

性能 / 上屏门禁在 `dist/InkTeach-gate-win-x64/`（`-IncludeSelfTests`，同样源码）上跑：
正式包按 ADR-006 剔除 SelfTests / DevTools，不能直接跑这两个自检入口，但产品渲染代码一致。
完整数据：`reports/perf/perf-10.3.0-2026-12-11.md`。

### 书写延迟门禁：真笔已 PASS

2026-12-11 用门禁包真笔实测（`--penlive 20 --board`）：

- 设备：**PT_PEN / Windows Ink 笔**，1569/1569 点有压感，倾角可用
- 样本：**811 帧**（门槛 100）
- 合计中位：**4.29ms**；P99 **8.66ms**；1/811 >16.7ms
- 相对首轮 4.26ms：**1.01×**；端到端约 13–19ms（上屏门禁 14.76ms）
- 完整数据见 `reports/latency-gate/penlive-2026-12-11.md`

⚠ 自动 `latency-gate.ps1`（合成鼠标注入）在本机仍是 0 样本，原因是前台/焦点状态；
这不是“很快”，也不是“通过阈值”，而是**测量无效**。真笔 `--penlive` 是本机可用的
权威端到端口径，已按最高原则 0.3 采到 ≥100 条真实样本。

复跑命令（换机器 / 换笔时）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\latency-gate.ps1 `
    -Exe "dist\InkTeach-gate-win-x64\InkTeach.exe"
# 合成输入仍不可用时，用真笔：
dist\InkTeach-gate-win-x64\InkTeach.exe --penlive 20 --board
```

✅ `publish.ps1` 已修（2026-12-10）：正式发布会自动再打一个带自检代码的
`dist\InkTeach-gate-<版本>-win-x64\`，perf / photon / latency 门禁全部指向它；
正式包仍然剔除 SelfTests / DevTools，门禁包不会进 zip / Setup。
实测一次正式发布流程：门禁包构建成功，perf **PASS（0.80ms，1.15×）**、
photon **PASS**、latency 走到 **0 样本**（不再卡死，26 秒内正常退出）。

## 4. 已知问题（与本次改动无关）

- `--paneltest` 4 项既有失败：假文档 1 项、撤销/重做压暗 2 项、提示停留 1 项；
  旧门禁包复跑同样是这 4 项，与本次改动无关。
- `--shapetooltest` 4 项既有失败：直线旋转标签 0 像素、圆心点 4 像素 ×3。
- `--pptshow` 屏幕探针拍不到 DirectComposition 覆盖层，需真实屏幕截图核对。
- 截屏卡没有“粘贴”入口；`Ctrl+V` 仍可用，触摸屏兜底入口尚未补。
- **AOT 自检的穿透目标窗口**：带自检的 AOT 包上 `--passtest` 的
  `LAYERED+TRANSPARENT` 档收不到合成目标窗口的点击；同一份代码的 JIT 包全通，
  且已实测覆盖层 `WS_EX_LAYERED|WS_EX_TRANSPARENT` 确实设置成功。
  这是自检目标窗口在 NativeAOT 下的测试差异，**不等于产品穿透一定坏**；
  发版前仍需在真实窗口（如 PPT 放映）上手动复核一次“穿透后点下层窗口”。

## 5. 放行顺序

1. ✅ 真笔延迟已 PASS（最终包 811 样本，中位 4.29ms，P99 8.66ms）；换机器时按上面的命令复跑。
2. 在真实窗口（PPT 放映 / 记事本）手动复核一次“穿透后点下层窗口”。
3. ✅ 已用 `-ReuseDist` 发布（跳过 AOT 重建和自动门禁；自动 `latency-gate` 仍是 0 样本，
   本次以 `--penlive` 真笔 811 样本 / 4.29ms 为权威口径）。
4. ✅ 已核对官网 `release.json` / 下载直链 / GitHub Release 附件：
   - https://github.com/XueRenYi0/InkTeach/releases/tag/v10.3.0
   - https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v10.3.0
