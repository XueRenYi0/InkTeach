# 图片 → 文字 / 题卡 · 中文卷面 22 张（归档）

测试时间：2026-11-10；工作区：`reports/ai-image-test/`。

## 用的模型

| 环节 | 服务商 | 模型 | 说明 |
|---|---|---|---|
| 图片 → 文字 | DashScope（阿里百炼） | `qwen3.5-ocr` | 就是“千问 3.5”的 OCR 版本；22/22 成功，1.2–2.0 秒 |
| 文字 → 题卡 | DeepSeek | `deepseek-flash` | `thinking:{type:disabled}` 必开；关闭后 2.5 秒，不开会烧光 token 变空输出 |
| 图片 → 题卡（对比，未采用） | 硅基流动 | `Qwen/Qwen3-VL-30B-A3B-Instruct` | 也能成，但一张要 53 秒，课堂不可用 |

## 结果

- OCR：22/22 成功，两次一致 17/22（差异均为 1 个标点）
- 题卡：22/22 成功，首轮共 35 张；单次中位 3.1s，范围 1.9–3.9s
- 两轮题干一致：20/22
- 直接图片→题卡（Qwen3-VL）4/4 成功，最长 53.5s → 不采用

## 每张样本

| 样本 | 图片 | OCR秒 | OCR一致 | 字数 | 卡片数 | 题卡秒(两轮) | 数字保留 | 题干一致 | 文字 | 卡片 |
|---|---|---|---|---|---|---|---|---|---|---|
| img01 | `reports/beautify-research/csharp/img01-beautified.png` | 1.78 | True | 336 | 1 | 3.1/2.86 | 1.0 | True | `cn22/img01-ocr.txt` | `cn22/img01-cards.json` |
| img02 | `reports/beautify-research/csharp/img02-orig.png` | 1.44 | True | 236 | 1 | 2.72/3.38 | 0.9 | False | `cn22/img02-ocr.txt` | `cn22/img02-cards.json` |
| img03 | `reports/beautify-research/csharp/img03-orig.png` | 1.33 | True | 318 | 2 | 2.87/3.58 | 0.89 | True | `cn22/img03-ocr.txt` | `cn22/img03-cards.json` |
| img04 | `reports/beautify-research/csharp/img04-beautified.png` | 1.44 | True | 308 | 2 | 3.14/2.95 | 0.67 | True | `cn22/img04-ocr.txt` | `cn22/img04-cards.json` |
| img05 | `reports/beautify-research/csharp/img05-beautified.png` | 1.68 | True | 327 | 1 | 3.19/2.29 | 0.83 | True | `cn22/img05-ocr.txt` | `cn22/img05-cards.json` |
| img06 | `reports/beautify-research/csharp/img06-beautified.png` | 1.66 | True | 397 | 1 | 2.86/2.84 | 0.83 | True | `cn22/img06-ocr.txt` | `cn22/img06-cards.json` |
| img07 | `reports/beautify-research/csharp/img07-orig.png` | 1.21 | True | 278 | 1 | 1.88/2.26 | 0.86 | True | `cn22/img07-ocr.txt` | `cn22/img07-cards.json` |
| img08 | `reports/beautify-research/csharp/img08-beautified.png` | 1.89 | False | 376 | 3 | 3.58/3.54 | 1.0 | True | `cn22/img08-ocr.txt` | `cn22/img08-cards.json` |
| img09 | `reports/beautify-research/csharp/img09-orig.png` | 1.38 | True | 307 | 1 | 2.9/3.18 | 1.0 | True | `cn22/img09-ocr.txt` | `cn22/img09-cards.json` |
| img10 | `reports/beautify-research/csharp/img10-beautified.png` | 1.76 | True | 461 | 3 | 3.66/3.59 | 0.5 | True | `cn22/img10-ocr.txt` | `cn22/img10-cards.json` |
| img11 | `reports/beautify-research/csharp/img11-beautified.png` | 1.37 | False | 276 | 2 | 2.7/3.06 | 0.75 | True | `cn22/img11-ocr.txt` | `cn22/img11-cards.json` |
| img12 | `reports/beautify-research/csharp/img12-beautified.png` | 1.33 | True | 252 | 2 | 3.49/3.5 | 0.89 | True | `cn22/img12-ocr.txt` | `cn22/img12-cards.json` |
| img13 | `reports/beautify-research/csharp/img13-beautified.png` | 1.61 | True | 357 | 1 | 3.23/2.69 | 0.82 | False | `cn22/img13-ocr.txt` | `cn22/img13-cards.json` |
| img14 | `reports/beautify-research/csharp/img14-beautified.png` | 1.97 | False | 456 | 2 | 3.88/3.48 | 1.0 | True | `cn22/img14-ocr.txt` | `cn22/img14-cards.json` |
| img15 | `reports/beautify-research/csharp/img15-beautified.png` | 1.44 | True | 302 | 1 | 2.71/2.89 | 1.0 | True | `cn22/img15-ocr.txt` | `cn22/img15-cards.json` |
| img16 | `reports/beautify-research/csharp/img16-beautified.png` | 1.35 | True | 302 | 1 | 2.58/2.45 | 1.0 | True | `cn22/img16-ocr.txt` | `cn22/img16-cards.json` |
| img17 | `reports/beautify-research/csharp/img17-beautified.png` | 1.65 | False | 324 | 3 | 3.42/3.69 | 1.0 | True | `cn22/img17-ocr.txt` | `cn22/img17-cards.json` |
| img18 | `reports/beautify-research/csharp/img18-beautified.png` | 1.48 | True | 345 | 1 | 3.19/3.08 | 1.0 | True | `cn22/img18-ocr.txt` | `cn22/img18-cards.json` |
| img19 | `reports/beautify-research/csharp/img19-beautified.png` | 1.4 | False | 297 | 1 | 3.04/3.23 | 1.0 | True | `cn22/img19-ocr.txt` | `cn22/img19-cards.json` |
| img20 | `reports/beautify-research/csharp/img20-beautified.png` | 1.45 | True | 320 | 3 | 3.33/3.38 | 1.0 | True | `cn22/img20-ocr.txt` | `cn22/img20-cards.json` |
| img21 | `reports/beautify-research/csharp/img21-beautified.png` | 1.77 | True | 335 | 1 | 3.12/3.05 | 1.0 | True | `cn22/img21-ocr.txt` | `cn22/img21-cards.json` |
| img22 | `reports/beautify-research/csharp/img22-beautified.png` | 1.6 | True | 333 | 1 | 3.45/2.96 | 1.0 | True | `cn22/img22-ocr.txt` | `cn22/img22-cards.json` |

## 两轮都跑、结果却不一样的样本（需要人工看一眼）

| 样本 | 现象 |
|---|---|
| img02 / img13 | 题干措辞不同（LaTeX 写法差异，信息一致） |
| img03 | 一轮把两道题分开、一轮合并；拆分提示词改成“数组 + 小问合并”后稳定 |
| img10 | 第 3 题答案有一次漏了“去掉两个点”的限制 → 这类必须让老师核对 |
| img14 | 选择题答案一次 A、一次 C（模型自己也不稳） → 选择题答案一律标“请核对” |

## 失败/踩坑记录

1. `deepseek-flash` 不关思考：`completion_tokens=4096` 全是 reasoning，`content` 为空 → JSON 解析失败（img01/img10）。
2. 一张卷面多题时模型会连输出多个 JSON 对象；`json.loads` 报 `Extra data`。改为“输出数组 + 按平衡花括号逐个解析”。
3. 只说“整理成一道题卡”会把大题拆成多张卡（img01/img12）；提示词必须写明“同一道题的 (1)(2)(3) 合并”。
4. `response_format=json_object` 反而更差（img08 返回两个对象、解析报 Extra data）→ 不用。
5. 全尺寸 PNG 上传也能识别（1.8–2.0 秒），但 base64 约 4MB；接入时压到最长边 1600 再发，省流量、准确率不变。

## 复现

```
python reports/ai-image-test/run_suite_cn3.py   # 22 张 × 2 轮（OCR + 题卡）
```