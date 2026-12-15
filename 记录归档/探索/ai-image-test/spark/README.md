# 讯飞星辰 MaaS 实测（2026-11-11）

Key：`ak-...`（已存 `API-KEYS.local.json`，id=`xfyun-maas`）。
接口：`POST https://maas-api.cn-huabei-1.xf-yun.com/v2/chat/completions`（`Authorization: Bearer <ak>`）。

## 现状

- `/v2/models` 授权后能列出 **33 个模型**，全是对话/文本模型：
  `spark-x2.5/2.6`、`xopdeepseekv4flash0731`、`xopqwen35397b`、`xopqwen36v35b`、
  `xopglm5/51/52/53`、`xopkimik25/26/27code` 等；
- **没有 PaddleOCR-VL-1.6**（也不在 `/v2/models` 里，说明它不在 chat 这条线）；
  官方模型广场确实写了 PaddleOCR-VL-1.6，但要拿到它的 **Model ID / 专用端点** 才能调。

## 唯一能看图的：`xopqwen36v35b`（Qwen3.6-VL-35B）

6 张中文卷面，同一提示词：

| 样本 | 耗时 | 字数 | 数字差异 |
|---|---|---|---|
| img01 | 1.82s | 388 | 无 |
| img02 | 1.57s | 244 | 无（但符号错，见下） |
| img05 | 1.71s | 233 | 丢 `163`（手写 P163，忽略是对的） |
| img10 | 1.69s | 379 | 丢 `4` |
| img13 | 1.62s | 242 | 无 |
| img21 | 1.78s | 327 | 无 |

**关键问题**：img02 第 C 项它读成 `m < 16`，而卷面印刷是 `m > 16`（红笔在 `>` 上划了一道）——
和 `qwen3.5-omni-flash` 一样跟着批改走。`qwen3.5-ocr` 在这张上是正确的。

## 结论

- 速度与 qwen3.5-ocr 相当（1.6–1.8s），LaTeX 也正常；
- 但**会被红笔带偏**，不能做默认；
- PaddleOCR-VL-1.6 待拿到 Model ID 再测。
