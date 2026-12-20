# InkTeach 11.0.2 发布检查单

版本：`11.0.2`  
日期：2026-12-20  
类型：P0 自动更新零数据丢失紧急版本（同时包含非置顶全屏、贴边隐藏、九宫格与新用户默认优化）

## 核心改动

- **自动更新零数据丢失改造与旧备份个人文件自动抢救（P0）**：废除旧换壳脚本对整个运行目录 `Rename-Item` 与父目录 `*.old-*` 盲删，改为原地文件级安全替换并带失败回滚；新增目录安全白名单与系统高危目录保护；老版本升级时若存在旧换壳产生的 `*.old-*`，首次启动原子搬回个人文件（冲突绝不覆盖、搬不净绝不删备份）。
- **修复白板 / PDF / 视频展台非置顶全屏被任务栏遮挡**：非置顶全屏切换为标准全屏应用窗口（`WS_EX_APPWINDOW` + `ITaskbarList2.MarkFullscreenWindow`），原生隐藏任务栏并支持 `Alt+Tab` / 任务栏切回。
- **修复开启贴边隐藏后未贴边时退出按钮闪烁消失**：未贴近屏幕边缘时锁定展开态。
- **翻页与缩放条九宫格所见即所得与淡出优化**：仅「左右对称」档位显示对侧精简边缘条，闲置淡出改为整体分层透明。
- **优化全新安装用户默认配置**：仅首次全新安装生效，已保存配置的老用户升级保持不变。

## 自检与门禁

| 项目 | 结果 |
| --- | --- |
| `--unittest UpdateSafety` | **3/3 通过** |
| `--unittest Update` | **6/6 通过** |
| `--updatetest` | **48/48 通过** |
| `--unittest UiProfile` | **17/17 通过** |
| `--unittest PageZoomBar` | **8/8 通过** |
| `--unittest WindowZOrder` | **1/1 通过** |
| `--profiletest` | **168/168 通过** |
| `--hidetest` | **18/18 通过** |
| `--paneltest` | **343/343 通过** |
| `--ppttest` | **PASS** |
| `tools/check-all.ps1` | **PASS（6/6：0 新警告、tree/section/module 索引、headers、structure 基线）** |
| AOT 性能门禁 `perf-gate.ps1` | **本次跳过**：应用户要求跳过耗时的 AOT 性能门禁，直接先发版（未执行） |

## 绿色版根目录核对

`dist\InkTeach-11.0.2-win-x64\` 根目录全部条目：

- `assets\`
- `plugins\`
- `使用说明\`
- `InkTeach.exe`（13,669,376 字节，SHA256 `3fe909e462cfcbedcf02921b406ed3315c962d773cc75d58f89e6285a8fa450b`）
- `LICENSE.txt`（35,149 字节，SHA256 `3972dc9744f6499f0f9b2dbf76696f2ae7ad8af9b23dde66d6af86c9dfb36986`）
- `PRIVACY.md`（3,535 字节，SHA256 `87237991f5e1a5c29134ddde151564a6a1ea8cdb2c66bb27e13f4ce958779e6b`）
- `THIRD-PARTY-NOTICES.md`（17,201 字节，SHA256 `648e90e87a4d0007fe3e5b4f3a7783237f76989d1af25875bb09b2e8b0632987`）

## 本地产物

- 绿色版：`dist\InkTeach-11.0.2-win-x64.zip`（17,058,821 字节 / 16.3 MB，SHA256 `c88261d76b6c801ec694c6f279d4a6574c64ea21cfadd110cbbc2c758f865f6d`）
- 安装包：`dist\InkTeach-Setup-11.0.2.exe`（14,213,563 字节 / 13.6 MB，SHA256 `d52ab2171fda615ad3056b2de9d9fd5a426fdc167b069e61de02e1a939023d9c`）

## 发布结果

- 源码提交：`6dbddae`（11.0.2 修复）＋ `e827d4a`（release: 11.0.2 更新清单与官网），tag `v11.0.2` 已推 `upstream/main`。
- GitHub Release：https://github.com/XueRenYi0/InkTeach/releases/tag/v11.0.2（7 个附件：zip、Setup、固定名副本、`update.json`）。
- GitCode 国内镜像：https://gitcode.com/XueRenYI0/InkTeach-Releases/releases/tag/v11.0.2（6 个附件 `http=200` 上传成功，镜像清单已更新为 `11.0.2`）。
- 官网 / OSS：`docs\release.json` 与官网版本已更新并随 `e827d4a` 提交；阿里云 OSS 部署因本机缺少 `tools\oss-site.local.json` 未执行（脚本跳过）。
- 更新清单：`update.json` version `11.0.2`，SHA256 `c88261d76b6c801ec694c6f279d4a6574c64ea21cfadd110cbbc2c758f865f6d`。
- 最新 `git log -2 --oneline`：
  - `e827d4a release: 11.0.2 更新清单与官网`
  - `6dbddae fix(11.0.2): 自动更新零数据丢失与抢救、非置顶白板真全屏、贴边退出与新用户默认优化`
