# 百度千帆（Qianfan）OCR 实测（2026-11-11）

- 鉴权：`Authorization: Bearer bce-v3/...`（已存 `API-KEYS.local.json`，id=`qianfan`）
- 接口：`POST https://qianfan.baidubce.com/v2/chat/completions`
- 账号权限：截图显示已勾选「百度千帆-模型服务 / 应用开发 / AI开放能力 …」

## 结论

**千帆的 OCR 模型目前不可用/不稳定，不用。**

| 模型 | 实测 | 结论 |
|---|---|---|
| `qianfan-ocr` | img02 3.1s、结果不错；img13 只出 42 字；img01 57s 输出 5121 字；img21 13.4s/1381 字 | **不稳定**，同一套参数时快时慢、时对时错 |
| `paddleocr-vl-0.9b` | 240s 超时 | 不可用（可能未部署/排队） |
| `pp-structurev3` | 240s 超时 | 不可用 |
| `deepseek-ocr` | 18.9s，输出 Python 代码/垃圾 | 不可用 |
| `qwen3-vl-30b-a3b-instruct` | `401 invalid_model` | 账号没有该模型权限 |
| `ernie-5.1` | `400 image_url is only supported by certain models` | 不是视觉模型 |

## qianfan-ocr 6 张明细

| 样本 | 耗时 | 字数 | 与 qwen 相似度 | 数字差异 |
|---|---|---|---|---|
| img01 | 57.06s | 5121 | 0.060 | 多一堆（草稿全读） |
| img02 | 3.08s | 155 | 0.844 | 无（`(-3,-4)` 读成 `(3,-4)`） |
| img05 | 3.74s | 206 | 0.715 | 丢 `0,2` |
| img10 | 3.68s | 231 | 0.644 | 丢 `2,4` |
| img13 | 1.51s | 42 | 0.234 | 丢 `11,15,170,3,4,60`（严重截断） |
| img21 | 13.35s | 1381 | 0.315 | 多一堆（草稿全读） |

## 价格

千帆价格页是动态页，抓不到稳定的官方单价；以控制台「模型服务 → 计费」为准。
按本次用量（prompt ~1000 tokens、completion 100–4000）估算，单张成本与
`qwen3.5-ocr` 同一量级或更高，但**结果不可用，价格没有意义**。

## 文件

- `qianfan-ocr__img*.txt`、`qwen3-vl-30b-a3b-instruct__img*.txt`（空）
- `results_qianfan-ocr.json` / `results_qwen3-vl-30b-a3b-instruct.json`
- 脚本：`qianfan_ocr_probe.py`、`qianfan_bench.py`
