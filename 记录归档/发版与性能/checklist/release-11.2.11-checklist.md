# InkTeach 11.2.11 发布检查单

版本：`11.2.11`  
日期：2026-12-29  
类型：日常小版本（定格态按键分发优化）

## 核心改动

- **定格态按键按自定义快捷键精确分流**：以用户自定义快捷键配置为唯一依据。定格期间按清屏、橡皮擦、画笔、撤销、退出定格等批注快捷键，均由 InkTeach 直接执行（与鼠标点击同源），并实时响应自定义改键。
- **底层翻页与常规输入原样透传**：定格期间保持画布偏移锁死、笔迹钉在原处，同时将底层翻页 / 方向键（↑↓ / ←→ / PageUp / PageDown）、滚轮与常规打字原样透传给底层窗口（WPS / Excel 等），两层互不干扰；未定格态原有行为保持不变。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/check-all.ps1` | **PASS（6/6，61s，0 new warnings）**：build/warnings、tree-map（fresh，562 行）、section-map、module-map、headers、structure（baseline holds：78 large files，22 wide fields） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：显式复跑记录平均 **1.20 ms**（最大 1.69 ms），总帧平均 1.55 ms（最大 2.10 ms），相对 11.2.10 基线 1.17 ms = **1.02 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：显式复跑 **9.48 ms / 1.14 个刷新周期 / 0 项失败**（门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **0.98 ms**，均值 1.96 ms，P99 **8.71 ms**，输入→收到消息 0.15 ms，Present→屏幕亮 9.18 ms，样本 **1363**（门槛 ≥ 100） |

> 说明：按最高原则 1 与本次发布要求，未跑 47 项全量自检，也未额外跑专项自检（功能由用户真机体验验收；新增 E2E / 单元测试已随代码提交）。本次按单据使用 `-SkipChecks`，`publish.ps1` 不会自动构建门禁包，已按 `publish.ps1` 同参数补齐构建 AOT 门禁包 `dist\InkTeach-gate-win-x64\InkTeach.exe` 并带真实 `plugins\` 显式跑 perf / photon / latency 三项门禁均 PASS。

## 本地产物

- 绿色版：`dist\InkTeach-11.2.11-win-x64.zip`（16.7 MB，17,507,503 字节，SHA256 `FCCE2E58E637025437B6ABD724BA2D8098B88557FDD42B6F07D519E4405E2915`；zip 内 33 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.2.11.exe`（13.9 MB，14,553,855 字节，SHA256 `F4217833F8725AD1189DB26D0096631F5F428C6F627F3A86DABA7470D6B1B0D4`）
- 绿色版根目录条目人工过目：顶层共 4 个条目——`InkTeach.exe`、`assets\`、`plugins\`、`使用说明\`；协议/说明文件 `LICENSE.txt`、`PRIVACY.md`、`THIRD-PARTY-NOTICES.md`、`使用说明.txt` 均在 `使用说明\` 内；无 `plugins\plugins` 重复层级、无 `SelfTests` / `DevTools`、无 `.pdb` / `doc-audit` 残留、无散落文件。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录，当前 `dist\` 仅保留 `InkTeach-11.2.11-win-x64.zip` 与 `InkTeach-Setup-11.2.11.exe` 两件正式产物。

## 发布结果

- 源码提交：`de9a38bb`（11.2.11 功能、测试、索引与版本号）＋ `a757ba6d`（11.2.11 更新清单与官网），tag `v11.2.11` 指向 `a757ba6d` 并已推 `upstream/main`。
- 推 GitHub 时首次直连返回 `Connection was reset`，按上版方式使用本机代理 `127.0.0.1:54896` 完成 `git push upstream main`、tag 推送、GitHub Release 与 GitCode 镜像发布。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.2.11（3 个附件：`InkTeach-11.2.11-win-x64.zip`、`InkTeach-Setup-11.2.11.exe`、`update.json`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.2.11（2 个附件上传 `http=200`：`InkTeach-11.2.11-win-x64.zip`、`InkTeach-Setup-11.2.11.exe`；镜像 `update.json` 已更新为 11.2.11）
- 更新清单：`update.json` version `11.2.11`，`stableVersion` `11.2.10`；官网 `docs\release.json`（稳定版 11.2.10 / 当前版 11.2.11）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 与下载页已同步；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- 第 6 步旧仓库过渡清单按默认跳过（未传 `-WithLegacy`）。
- jsDelivr 缓存刷新：已执行 `curl.exe` 刷新 `update.json`，返回 `status: finished`（CF / FY 均刷新）。
