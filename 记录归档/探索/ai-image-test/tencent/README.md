# 腾讯云 OCR 实测记录（2026-11-11）

- 鉴权：`SecretId` + `SecretKey`（TC3-HMAC-SHA256），已存 `API-KEYS.local.json`（id=`tencent-ocr`）
- 接口：`POST https://ocr.tencentcloudapi.com`，`X-TC-Version: 2018-11-19`，`Region=ap-guangzhou`

## 结论

**不用腾讯做“图片 → 题卡”。** 和百度通用 OCR 同一类问题：

- 没有 LaTeX：`x²` → `x2`，分式被拆成两行；
- **不区分手写**：红笔 `r₁=2, M(4,3)`、答案、草稿全按正文读（img21 读出 1415–1526 字）；
- **贵**：通用印刷体后付费 0.15 元/次、高精度 0.50 元/次；免费额度只有 1000 次/月。
  对比 `qwen3.5-ocr` ≈0.0014 元/张。

教育场景的两个关键接口**用不了**：

| 接口 | 返回 | 原因 |
|---|---|---|
| `EduPaperOCR`（试卷识别） | `ActionOffline 接口下线` | 官方已下线 |
| `FormulaOCR`（公式识别） | `ActionOffline 接口下线` | 官方已下线 |
| `QuestionOCR`（试题识别） | `ResourceUnavailable.ResourcePackageRunOut` | 需要单独买资源包 |
| `QuestionSplitOCR`（试卷切题） | `ResourceUnavailable.ResourcePackageRunOut` | 需要单独买资源包 |

> 也就是说，腾讯能用的只有通用类；教育类要么下线、要么要先买包——**不建议为测试买**。

## 通用识别实测（6 张中文卷面）

| 接口 | 耗时范围 | 字数范围 | 与 qwen 相似度 | 有 LaTeX |
|---|---|---|---|---|
| GeneralBasicOCR | 0.61–1.00s | 193–1415 | 0.13–0.71 | 无 |
| GeneralAccurateOCR | 0.65–2.19s | 195–1526 | 0.18–0.72 | 无 |
| GeneralHandwritingOCR | 0.84–2.59s | 208–1410 | 0.14–0.71 | 无 |

- img02（红笔多）：三种接口都把 `(0,0) r₁=2. M(4,3)…` 抄进正文；
- img21（双页+草稿）：输出 1400+ 字，等于把草稿全读；
- 数字保留大多 1.0（因为全读进来了），但这不代表对——是“多读”而不是“读对”。

## 价格（2026-11-11，腾讯云后付费/资源包）

| 接口 | 免费额度 | 后付费 | 资源包 |
|---|---|---|---|
| 通用印刷体识别 | 1000 次/月 | 0.15 元/次起 | 1000 次 120 元 |
| 通用文字识别（高精度） | 1000 次/月 | 0.50 元/次起 | 1000 次 400 元 |
| 试题识别 / 试卷切题 | 无 | 需资源包 | 控制台询价 |

## 推荐度

| 场景 | 推荐 | 说明 |
|---|---|---|
| 图片→题卡 | ★ | 无 LaTeX、抄手写、贵；继续 qwen3.5-ocr |
| 干净印刷页 OCR | ★★ | 能用，但百度更便宜 |
| 试卷切题 | — | 接口要买包，没测成 |

## 文件

- `GeneralBasicOCR__img*.txt`、`GeneralAccurateOCR__img*.txt`、`GeneralHandwritingOCR__img*.txt`
- `results.json`：耗时/字数/相似度/数字保留
- 脚本：`reports/ai-image-test/tencent_probe.py`、`tencent_actions.py`、`tencent_bench.py`
