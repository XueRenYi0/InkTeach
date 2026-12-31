# InkTeach 11.4.2 发布检查单

版本：`11.4.2`  
日期：2026-12-31  
类型：小版本功能优化（多边形手绘识别：未闭合容错升级 + 正方形/三角形自动规整）

## 核心改动

- **未闭合多边形容错升级**：
  - [ShapeRecognize.cs](../../../src/InkEngine/Shapes/ShapeRecognize.cs) 正方形与三角形收口缺口自动补全，单边覆盖率放宽至 45%（常规仍要求 ≥90%，仅容错一条边 ≥45% 且其余边 ≥85%）；
  - 严格守住 V 形 / U 形折线与超大缺口（>40% 周长）防误触，不误认闭合多边形；
  - [PointCloudRecognizer.cs](../../../src/InkEngine/Shapes/PointCloudRecognizer.cs) 候选由前 4 名放宽到前 5 名，给未闭合三角形/正方形多留一档候选，几何拟合仍由真实墨迹验收兜底。
- **正方形与三角形自动规整**：
  - 正方形吸附：长宽比 ≤1.12（`SquareAspectRatioMax`）的矩形按均值等边化，保留中心与姿态角，正放与斜放均支持，须通过真实墨迹偏差复核（≤0.085 对角线）才采纳；长方形不误吸；
  - 三角形规整：按优先级等边 > 等腰直角 > 直角 > 等腰 > 一般三角形底边拉平，保持重心尽量不变，同样经真实墨迹偏差复核（≤0.085 对角线）才采纳，一般斜三角形不强行掰正。
- **版本与更新说明**：
  - [InkTeach.csproj](../../../src/InkTeach/InkTeach.csproj) 升至 `11.4.2`；
  - [HelpUi.cs](../../../src/InkUi/Panels/HelpUi.cs) `ReleaseNotesEntries` 顶部新增 `11.4.2`（`2026-12-31`）条目，写出未闭合容错升级与正方形/三角形自动规整两项更新；
  - 重新生成 [docs/tree-map.md](../../../docs/tree-map.md) 与 [docs/section-map.md](../../../docs/section-map.md)。
- **L1 单测**：
  - 新增 [UnitTests.ShapeRecognize.cs](../../../src/InkTeach/SelfTests/Unit/UnitTests.ShapeRecognize.cs)，覆盖未闭合正方形/三角形、V/U/大缺口守卫、正方形吸附（正放/斜放/近方形/长方形不误吸）与三角形五类规整及普通斜三角形不硬掰，共 **11 项**，已注册到 [UnitTestRunner.cs](../../../src/InkTeach/SelfTests/Unit/UnitTestRunner.cs)。

## 自检与 AOT 门禁

| 项目 | 结果 |
| --- | --- |
| `tools/gen-tree-map.ps1` / `gen-section-map.ps1` | 已重新生成：tree-map 589 行（530 files）、section-map 145 files |
| `tools/check-all.ps1` | **PASS（6/6，0 new warnings）**：发布前手动跑 58s；正式发布脚本内复跑 123s；build/warnings、tree-map、section-map、module-map、headers、structure（baseline holds：76 large files，22 wide fields）全部 OK |
| Debug 编译 | **0 警告 / 0 错误**（13.27s） |
| `--unittest` | **355 passed / 0 failed / 10941 ms**（含本版全部 11 项 `ShapeRecognize` 新增单测） |
| AOT 性能门禁 `perf-gate.ps1` | **PASS**：16 条 fps 行（118.0–120.2），记录平均 **1.21 ms**（最大 1.72 ms），总帧平均 1.56 ms（最大 2.09 ms），相对 11.4.1 基线 1.23 ms = **0.98 倍**（门槛 ≤ 1.5 倍） |
| AOT 上屏延迟门禁 `--photongate` | **PASS**：发布脚本内 exit=0；同步 `latency-gate` 实测 `Present→屏幕亮` **14.37 ms**（≈ 1.72 帧，门槛 ≤ 3 个刷新周期） |
| AOT 书写延迟门禁 `latency-gate.ps1` | **PASS**：中位 **1 ms**，均值 1.96 ms，P99 **8.65 ms**，输入→收到消息 0.16 ms，Present→屏幕亮 14.37 ms，样本 **1348**（门槛 ≥ 100），`--latbench` 耗时 26.7s |

> 说明：本次正式发版未传 `-SkipChecks`，`release.ps1` → `publish.ps1` 自动构建干净正式包（剔除 SelfTests / DevTools）＋带自检代码的 AOT 门禁包并自动跑完三项门禁，全部 PASS。三项门禁 PASS 后首次推送 `upstream main` 因直连 GitHub 被重置连接（exit=128）；设置系统代理 `HTTPS_PROXY`/`HTTP_PROXY=http://127.0.0.1:54896` 后以 `-ReuseDist` 续跑（前提：三项 AOT 门禁已全部 PASS，产物未重建），完成推送、tag、GitHub Release、GitCode 镜像与 `dist\` 清理。

## 本地产物

- 绿色版：`dist\InkTeach-11.4.2-win-x64.zip`（11.1 MB，11,641,064 字节，SHA256 `05958999436E5A096D499B979D824DAEFCA50E335CBDA0A6C05D76A5C7203FD8`；zip 内 30 个条目，0 个反斜杠条目）
- 安装包：`dist\InkTeach-Setup-11.4.2.exe`（10.0 MB，10,482,820 字节，SHA256 `1D04F55CE704D0EA758FE224D9D65A2F1368B5470981E416C5C455BE6C23585D`）
- 绿色版根目录条目核验：顶层共 4 个条目——`InkTeach.exe`、`assets/`、`plugins/`、`使用说明/`；`使用说明/更新说明.txt` 存在；`plugins/` 仅含 `plugins/pdfium/`（无 `plugins/ai/`）；无 `SelfTests`、`DevTools`、`.pdb`、`doc-audit` 残留。
- `dist\` 清理确认：`release.ps1` Step 7 已自动清理 9 项中间文件/目录（含 `release-notes-11.4.2.md`、`doc-audit-11.4.2.md`、门禁包与中间目录等），当前 `dist\` 仅保留 `InkTeach-11.4.2-win-x64.zip` 与 `InkTeach-Setup-11.4.2.exe` 两件正式产物。

## 发布结果

- 源码提交：`c0e99cc84c4151e152d7104b97a4d3aa94cb168d`（feat(11.4.2)：优化多边形未闭合容错与正方形/三角形自动规整，含代码/单测/csproj/HelpUi/索引）＋ `c59474b7eec342f100e3254392a1d72f63655e52`（release: 11.4.2 更新清单与官网），tag `v11.4.2` 指向 `c59474b7eec342f100e3254392a1d72f63655e52` 并已推 `upstream/main`；归档提交为 `docs: 11.4.2 发布结果、性能与检查单`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.4.2（3 个附件均已上传：`InkTeach-11.4.2-win-x64.zip` 11,641,064 字节 sha256 `05958999436e5a096d499b979d824daefca50e335cbda0a6c05d76a5c7203fd8`、`InkTeach-Setup-11.4.2.exe` 10,482,820 字节 sha256 `1d04f55ce704d0ea758fe224d9d65a2f1368b5470981e416c5c455be6c23585d`、`update.json` 1,556 字节 sha256 `58bafd0be35c477cd4db8f70c3fc227e8436a6228b1111f3f2a86da5a8dc1c4a`）
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.4.2（2 个附件上传 `http=200`：`InkTeach-11.4.2-win-x64.zip`、`InkTeach-Setup-11.4.2.exe`；镜像 `update.json` 已更新为 11.4.2）
- 更新清单：`update.json` version `11.4.2`，`stableVersion` `11.4.1`，`notes` 长度 159 字；官网 `docs\release.json`（稳定版 11.4.1 / 当前版 11.4.2）、`docs\index.html`、JSON-LD / `docs\sitemap.xml` 已同步；OSS 未配置 `tools\oss-site.local.json`，按脚本跳过。
- jsDelivr 缓存刷新：已执行 `curl.exe -s --max-time 25 --proxy http://127.0.0.1:54896 "https://purge.jsdelivr.net/gh/XueRenYi0/InkTeach@main/update.json"`，返回 `status: finished`（CF / FY 均 `true`，`throttled: false`，id `NW7RlP1NLZHK4FiO`，timestamp `2026-12-31T00:11:38.183Z`）。
