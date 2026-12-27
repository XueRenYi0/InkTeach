# InkTeach 11.2.1 发布检查单

版本：`11.2.1`  
日期：2026-12-27  
类型：日常小版本（PPT 多指触控修复 + 函数图像变换与隐藏轴局部裁剪 + 发布产物精简）

## 核心改动

- **PPT 放映多指触控修复**：修复工具栏丢失捕获后画布无法连续书写 / 擦除的问题；修复多指同时触碰工具栏与画布时手势卡死的问题；补充 `--ppttouchtest` 回归验证。
- **函数图像变换与局部裁剪**：初等 / 三角 / 自定义函数新增统一「图像变换」子面板（翻折、整体 / 横坐标绝对值、平移、横向 / 纵向伸缩、原图残影）；锐利折点精确采样，动切线支持导数与解析式包装；隐藏坐标系时支持四向裁剪手柄局部裁剪并支持一步撤销。
- **发布包结构精简**：`publish.ps1` 移除固定名副本与 full 别名；GitHub 与 GitCode 发行版仅保留带版本号安装包与绿色包（GitHub 另带 `update.json`），官网直链同步为带版本号地址。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1`（`publish.ps1` 内） | **PASS（6/6，23s）**：build/warnings（0 new warnings）、tree-map、section-map、module-map、headers、structure |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：记录平均 **1.14 ms**（最大 2.15 ms），总帧平均 1.44 ms（最大 2.51 ms），fps 119.9–120.1，相对 11.2.0 基线 1.12 ms = **1.02 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：门禁包补跑读数 **10.34 ms / 1.24 帧 / 0 项失败**（均值 10.34 ms、中位 10.34 ms、P99 11.83 ms、31 次变色、刷新周期 8.33 ms，折合 1.24 个周期；门槛 ≤ 3 个周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.92 ms**，均值 1.68 ms，P99 **8.58 ms**，输入→收到消息 0.14 ms，Present→屏幕亮 9.94 ms，样本 **1361**（门槛 ≥ 100） |

> 本轮只执行正式发布流程（`publish.ps1` 内 `check-all` + 三项 AOT 门禁）；开发期 L1/L2 自检以功能提交 `6793aa0f` 为准，发版流程未额外重跑。

## 本地产物

- 绿色版：`dist\InkTeach-11.2.1-win-x64.zip`（16.6 MB，17,411,719 字节，SHA256 `1DEC367AB40063EE0BE20C170EE3310B7DFAFC2F4B02A7ECC0E08C6537B94FB0`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.2.1.exe`（13.8 MB，14,477,179 字节，SHA256 `7ADB7403DF49CC243CDC682D15595A320E91AD8D2189E578D35EEFA8010832E6`）
- 固定名副本：本次已随 `publish.ps1` 精简移除，未再生成/上传（`dist` 中留下的固定名与 full 别名文件是 11.2.0 旧产物，未参与本次发布）
- AOT 门禁包：`dist\InkTeach-gate-win-x64\InkTeach.exe`（20.06 MB，21,033,984 字节，版本 `11.2.1+6793aa0fba5c64c5c6653de0063a5b81a40c0704`）
- 绿色版根目录条目人工过目：顶层共 7 个条目——`InkTeach.exe`、`LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md` 及 `assets\`、`plugins\`、`使用说明\`；无 `plugins\plugins` 重复层级、无 `SelfTests` / `DevTools`、无 `.pdb` / `doc-audit` 残留、无新增散落文件（协议类文件仍在根目录，与 11.2.0 一致，`publish.ps1` 现状未改，未阻塞本次发版）。
- 发布日志：`dist\release-11.2.1.log`（UTF-16LE，完整保留 `check-all` / AOT 打包 / 三项门禁 / `sync-site.ps1` / git push / GitHub Release / GitCode Release 输出）

## 发布结果

- 源码提交：`6793aa0f`（11.2.1 功能）＋ `f1938eea`（11.2.1 更新清单与官网），tag `v11.2.1` 指向 `f1938eea` 并已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.2.1（**3 个附件**：`InkTeach-11.2.1-win-x64.zip` 17,411,719 字节、`InkTeach-Setup-11.2.1.exe` 14,477,179 字节、`update.json` 727 字节）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.2.1（**2 个 attach 附件**上传 `http=200`：`InkTeach-11.2.1-win-x64.zip`、`InkTeach-Setup-11.2.1.exe`；镜像 `update.json` 已更新为 11.2.1 并回读确认）
- 更新清单：`update.json` version `11.2.1`，`stableVersion` `11.2.0`（稳定包指针 11.2.0，sha256 `9752ee5f8999…`），当前版 SHA256 `1dec367ab40063ee0be20c170ee3310b7dfafc2f4b02a7ecc0e08c6537b94fb0`；`dist\update-mirror.json` 已同步。
- 官网：`docs\release.json` latest `11.2.1`（2026-12-27）/ 稳定 `11.2.0`（2026-12-26），`docs\index.html` JSON-LD / 首屏兜底与 `docs\sitemap.xml`（lastmod 2026-12-27）已同步；`sync-site.ps1` 校验 17 个文件无写死版本号；OSS 因缺少 `tools\oss-site.local.json` 跳过。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
