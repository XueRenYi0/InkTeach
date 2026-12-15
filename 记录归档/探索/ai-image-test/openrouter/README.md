# OpenRouter 实测记录（2026-11-11）

- 你给的 `sk-or-v1-4e59…` 是**管理/下发密钥**（`is_management_key=true`），不能直接调模型；
  我用它的 provisioning 接口建了一个推理子 key（`inkteach-ocr-test`，label `sk-or-v1-305…`），
  测试用的是子 key。两个都已存进 `API-KEYS.local.json`（id=`openrouter`）。
- 账户余额：$30 总额、已用 $23.44（测试前）。

## 资料：OpenRouter 里有什么

- 共 433 个模型，其中 **163 个能看图**。
- 和卷面 OCR 相关的：
  - `google/gemini-3.1/3.5/3.6/3.8-flash`、`gemini-3.1/3.8-pro`
  - `qwen/qwen3-vl-235b-a22b-instruct`、`qwen3-vl-30b-a3b-instruct`
  - `z-ai/glm-4.6v`、`inclusionai/ling-3.0-flash-vl`
  - `dots-studio/dots-3-note-preview:free`（文档解析，免费）
  - `nvidia/nemotron-3.5-super-vl:free`
- **没有** PaddleOCR-VL、Mistral OCR、教育切题类专用接口；OpenRouter 只有通用对话/视觉模型。

## 实测（6 张中文卷面；提示词：只提取印刷体、忽略手写、LaTeX）

| 模型 | 时间 | 单张成本 | 与 qwen 相似度 | 红笔样本 img02 | 推荐度 |
|---|---|---|---|---|---|
| **google/gemini-3.6-flash** | 3.4–4.9s | $0.0016 ≈ 0.012 元 | 高 | **`(-3,-4)`、`m>16` 全对** | ★★★★（高质量备选） |
| google/gemini-3.8-flash | 4.6–16.1s | $0.0017 ≈ 0.012 元 | 0.73–0.99 | 全对 | ★★★ |
| google/gemini-3.5-flash-lite | 3.3s | $0.0008 ≈ 0.006 元 | — | `(3,4)` ❌ | ★★ |
| google/gemini-3.1-flash-lite | 3.2s | $0.0007 ≈ 0.005 元 | — | `(3,-4)` ❌ | ★★ |
| qwen/qwen3-vl-235b | 6.6–15.1s | $0.0006 ≈ 0.004 元 | 0.75–0.99 | `(+3,-4)` ❌ | ★★ |
| inclusionai/ling-3.0-flash-vl | 8.6–24.3s | $0.0004 ≈ 0.003 元 | 0.72–0.99 | `(1+3,-4)` ❌ | ★★ |
| z-ai/glm-4.6v | 18.3s | $0.0007 | — | `(13,-4)`、`m<16` ❌ | ★ |
| dots-3-note-preview:free | 24.5s | 免费 | — | 输出为空（token 全花在思考） | ☆ |
| nemotron-3.5-super-vl:free | 11.7s | 免费 | — | 输出为空 | ☆ |

> `img02` 是那张红笔在 `>` 上划了一道、B 选项旁有手写数字的样本；
> 印刷体真值是 `(-3,-4)` 和 `m > 16`。

## 深入：关思考 / 地区限制 / 分辨率（2026-11-11 晚）

### 1）Gemini 3.x 不能关思考

`reasoning: {"enabled": false}` → `HTTP 400 Reasoning is mandatory for this endpoint and cannot be disabled.`
只能用 `effort: low / high`：

| 模型 | 设置 | 时间 | 成本 | img02 结果 |
|---|---|---|---|---|
| gemini-3.6-flash | low | 3.4–5.0s | ≈$0.0016 | 对 |
| gemini-3.6-flash | high | 27.6s | $0.0162 | 对 |
| gemini-3.8-flash | low | 7.2s | $0.0016 | 对 |
| gemini-3.8-flash | high | 38.7s | $0.0162 | 对 |

### 2）随后全部 403：地区限制

同一把 key、同一模型，几分钟后再调：
`403 This model is not available in your region.`（`failed_routing_step: Gate Endpoints with Geo Restrictions`）
**Gemini 在 OpenRouter 上对国内网络不可用**，之前能调通是命中了可用路由，不能当产品依赖。

### 3）之前的“符号错”不是接口问题，是**输入分辨率**

`qwen3-vl-235b` 同一提示词、同一张 img02：

| 输入最长边 | 时间 | 成本 | B 选项 |
|---|---|---|---|
| 1500px | 7–14s | $0.0005 | `(+3, -4)` ❌ |
| **2048px（原图）** | 7–9s | $0.00065 | **`(-3, -4)` ✅** |

全分辨率下，3 种提示词都能读对负号；1500px 时红笔压住负号，模型就丢了。
**结论：不是接口识别错，是缩图把负号缩没了。**

> 我们的 App 走的是原图 PNG（不缩到 1500），所以落在“2048”这一档，这也是 App 里
> `qwen3.5-ocr` 能读对 `(-3,-4)` 的原因。

### 4）全分辨率 6 张对比

| 模型 | 时间 | 单张成本 | 相似度 | img02 B |
|---|---|---|---|---|
| qwen3.5-ocr @2048 | 1.7–9.4s | ≈0.0014 元 | 0.84–1.00 | ✅ |
| qwen3-vl-235b @2048 | 7.4–16.8s | ≈0.0065 元 | 0.75–1.00 | ✅ |

**可用的“高质量备选”不是 Gemini，而是 `qwen3-vl-235b` + 原图分辨率**：
7–17 秒、约 6.5 元/千张，红笔样本能读对，且不受地区限制。

## 结论


1. **主链继续 `qwen3.5-ocr`**：1.5s、≈0.0014 元/张，仍然最快最便宜；
2. **Gemini 不能当产品备选**：思考关不掉（400），随后 403 地区限制，国内不稳定；
3. **可用的高质量备选 = `qwen3-vl-235b` + 原图分辨率**：7–17s、≈0.0065 元/张，
   红笔样本能读对；1500px 会丢负号，**不是接口问题**；
4. qwen3-vl-235b / ling 在缩图下会和手写/红笔串味，不能当默认；
5. OpenRouter 没有教育切题、去手写、纠偏接口，这几项还是百度 V2 最合适。

## 价格换算（每 1000 张）

| 模型 | 1000 张 |
|---|---|
| qwen3.5-ocr | ≈1.4 元 |
| ling-3.0-flash-vl | ≈2.9 元 |
| qwen3-vl-235b | ≈6.5 元（原图） |
| gemini-3.6-flash | ≈11.5 元（地区受限） |
| gemini-3.8-flash | ≈12 元（地区受限） |

## 文件

- `qwen_qwen3-vl-235b-a22b-instruct__img*.txt` 等：各模型 6 张输出
- `compare-BC.png`：**红笔样本 B/C 两行的模型输出对照图**（左原图、右各家文字）
- `critical-region.png`：原图 B/C 区域裁图
- `deep/`：关思考 / 提示词 / 分辨率矩阵，Gemini 输出
- `results_*.json`：耗时/成本/相似度/数字差异
- 脚本：`openrouter_probe.py`、`openrouter_bench.py`、`openrouter_gemini.py`、
  `openrouter_thinking.py`、`openrouter_prompt_matrix.py`、`openrouter_qwen235b.py`、`openrouter_fullres.py`
