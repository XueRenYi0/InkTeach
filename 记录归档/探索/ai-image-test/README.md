# 图片 → 文字 / 题卡 / AI 清理 · 测试总账（2026-11-10 ~ 11-11）

> 不用再复盘：结论、单价、推荐度、原始输出都在这里。
> 产品现状：**图片 AI 菜单只有「识别成题卡」+「识别作图」**；AI 去手写/纠正**没有接入**。

## 一、主链（已接入）

```
图片 → qwen3.5-ocr（认字） → deepseek-flash（整理成题卡，关思考） → 一张卡
```

| 环节 | 模型 | 耗时 | 单价 | 推荐度 |
|---|---|---|---|---|
| 图片→文字 | `qwen3.5-ocr`（阿里百炼） | 1.2–2.0s | ≈0.0014 元/张 | ★★★★★ |
| 文字→题卡 | `deepseek-flash`（关思考） | 1.4–1.9s（只题干） | ≈0.004–0.007 元/张 | ★★★★★ |
| 整链 | — | **≈3.3s** | **≈0.01 元/张** | — |

- 22 张中文卷面：OCR 22/22，题卡 22/22，共 35 张卡；两轮题干一致 20/22。
- 题库（22 张原文 + 卡片 JSON）：`cn22/`。
- 只题干 1.4–1.9s；带答案+解析 1.8–3.2s。

## 二、图片转文字模型横评（9 个百炼模型 × 6 张）

记录：`model-ocr/README.md`、`model-ocr/results.json`、`model-ocr/*.txt`（每个模型每张的原始输出）。

| 模型 | 中位耗时 | 推荐度 | 一句话 |
|---|---|---|---|
| **qwen3.5-ocr** | **1.6s** | ★★★★★ | 最快最准，不跟红笔批改走 |
| qwen3.5-omni-flash | 1.4s | ★★☆ | 快，但把 `m>16` 读成 `m<16`（跟红笔） |
| qwen3.8-flash | 8s（最慢 26s） | ★★★ | 排版最漂亮，课堂等不起 |
| qwen3-vl-plus | 5.4s | ★★★ | 稳，但没速度优势 |
| qwen-vl-ocr | 2.2s | ★★ | 输出包 ```latex，还抄手写答案 |
| qwen3.7-flash / plus | 20s / 21s | ★ | 思考 token 太多 |
| qwen3.6-flash / qwen3.5-flash | 9s / 8s | ★★ | 同上 |

## 三、AI 图片纠正 / 去手写（未接入）

| 模型 | 单价 | 耗时 | 推荐度 | 问题 |
|---|---|---|---|---|
| doubao-seedream-5-0-flash | 0.12 元/张 | 13–16s | ★★★（实验） | 两样本数字没变，但整页重画 |
| qwen-image-2.1-turbo | 0.10 元/张 | 13–17s | ★★（实验） | 把 `-3` 改成 `-8` |
| qwen-image-3.0 | 0.18 元/张 | 31–42s | ★ | 把“则”画成“刬” |
| Qwen/Qwen-Image-Edit-2509 | 0.30 元/张 | 37–60s | ★ | 最慢，丢过一个数字 |

**结论**：这些都是“重新画一张”，不是“原图擦除”。只能做实验功能/美化副本，
必须保留原图 + 自动 OCR diff。单价是主链的 10–100 倍。

记录：`image-edit/README.md`、`image-edit/results.json`、16 张输出图 + OCR 回读。

## 三·B、百度 OCR（2026-11-11 补测）

记录：`baidu-ocr/README.md`（含 Key 说明、各接口价格、去手写前后对照）。

| 能力 | 接口 | 价格 | 耗时 | 推荐度 | 结论 |
|---|---|---|---|---|---|
| 通用/高精度识别 | `general_basic` / `accurate_basic` | 0.005–0.01 元/次 | 0.3–1.2s | ★ | 无 LaTeX、抄手写、怕拍歪，不能做图片→题卡 |
| 试卷切题 | `paper_cut_edu` | 约 0.03 元/次 | 1.1–3.1s | ★★ | 能切题，但题干截断、选项丢失 |
| **文档去手写V2** | `remove_handwriting_v2` | **0.13 元/次** | 1.8–2.3s | ★★★★ | 目前最安全的去手写（擦笔画、不编内容）；但会擦掉被手写压住的印刷体 |
| **文档矫正增强V2** | `doc_crop_enhance_v2` | **0.13 元/次** | 1.4–1.8s | ★★★★ | 裁边/透视/转正，不改字；可和去手写串联 0.26 元 |

> 一个必看的坑：百度擦掉 `m > 16` 和 `(-3,-4)` 后，再 OCR 干净图，模型会**脑补**成
> `m < 0`、`(12/5, -9/5)`。所以去手写之后必须拿原图做数字 diff。

## 三·C、合合 TextIn xParse（2026-11-11 补测）

记录：`textin/README.md`。结论：**不做默认，也不做备选**。

- 公式 LaTeX 很规范（`\frac`、上下标），1 页 0.9–3.0s；
- 但**不区分手写**：红笔批改、答案、草稿全读进正文（img21 输出 2809 字，qwen 只有 335 字）；
- **贵**：0.35 T币/页 ≈ 0.35 元/页，是 `qwen3.5-ocr` 的约 **250 倍**；
- 只适合干净印刷页 / 电子 PDF。

## 四、直接图片→题卡（不采用）

`qwen3.8-flash` 5.7–6.5s、2/3 成功；`qwen3.7-flash` 13–58s。
两步（OCR + deepseek）≈3.3s 更快更稳，所以不改成一步。

## 五、文件地图

| 目录/文件 | 内容 |
|---|---|
| `cn22/` | 22 张中文卷面的 OCR 原文 + 卡片 JSON + README |
| `model-ocr/` | 9 个百炼 OCR 模型对比：结论、results.json、54 份原始输出、红笔划线裁图 |
| `image-edit/` | 4 个出图模型 × 2 任务 × 2 样本：结论、16 张图、OCR 回读、数字 diff |
| `image-edit2/` | 通用编辑模型第二轮（Wan2.7 / seedream 5.0 pro/flash）：对照图与结论 |
| `baidu-ocr/` | 百度 8 个接口：通用识别对比、试卷切题、去手写V2、矫正增强V2、价格与推荐度 |
| `textin/` | 合合 xParse：6 张样本 markdown、耗时、字数、价格（0.35 元/页）与结论 |
| `spark/` | 讯飞星辰 MaaS：33 个模型清单、唯一视觉模型 `xopqwen36v35b` 的 6 张实测 |
| `paddle-16/` | PaddleOCR-VL-1.6（讯飞 `xoppaddleocrv16`）：6 张实测、提示词实验、结论 |
| `tencent/` | 腾讯云 OCR：通用/高精度/手写 6 张实测；教育接口下线/缺资源包；价格 |
| `qianfan/` | 百度千帆 OCR：qianfan-ocr 不稳定、paddleocr-vl/pp-structure 超时、deepseek-ocr 乱码 |
| `qwen38/` | 千问 3.8 全系体验：flash 2 元/千张、max 30 元/千张；必须关思考+原图 |
| `openrouter/` | OpenRouter：163 个视觉模型清单、7 个实测；Gemini 3.6 Flash 为高质量备选 |
| `功能选型总账-2026-11-11.md` | **一页看全：OCR / 去手写 / 纠偏 / 切题 的时间、价格、推荐度** |
| `results*.json` / `report*.md` | 各轮跑分原始记录 |
| `run_suite_cn3.py` | 主链复现（22 张 × 2 轮） |
| `model_ocr_bench.py` / `image_edit_bench.py` / `direct_card_bench.py` | 三个横评脚本 |

## 六、复现命令

```
python reports/ai-image-test/run_suite_cn3.py        # 主链：OCR + 题卡
python reports/ai-image-test/model_ocr_bench.py      # 9 模型 OCR 横评
python reports/ai-image-test/image_edit_bench.py     # AI 去手写/纠正
```
